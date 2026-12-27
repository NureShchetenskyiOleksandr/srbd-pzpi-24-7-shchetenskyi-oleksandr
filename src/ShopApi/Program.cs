using System.Data;
using Dapper;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using ShopApi;

SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
DefaultTypeMap.MatchNamesWithUnderscores = true;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Db>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new()
    {
        Title = "Shop REST API",
        Version = "v1",
        Description = "REST API до бази даних магазину Shop (лабораторні роботи №1–2 з дисципліни «Серверні рішення баз даних»). " +
                      "Демонструє читання пов'язаних таблиць, виклик збережених процедур і функцій та обробку виняткових ситуацій, " +
                      "згенерованих на боці SQL Server."
    });
});

var app = builder.Build();

// ---------- Обробка виняткових ситуацій SQL Server ----------
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, code, title) = exception switch
    {
        SqlException { Number: >= 51000 and < 52000 } e => (StatusCodes.Status400BadRequest, "BUSINESS_RULE", e.Message),
        SqlException { Number: 50000 } e => (StatusCodes.Status409Conflict, "DB_RULE_VIOLATION", e.Message),
        SqlException { Number: 547 } => (StatusCodes.Status409Conflict, "FOREIGN_KEY", "Порушено зв'язок між таблицями"),
        SqlException { Number: 2627 or 2601 } => (StatusCodes.Status409Conflict, "DUPLICATE_KEY", "Запис з таким ключем уже існує"),
        SqlException => (StatusCodes.Status500InternalServerError, "DB_ERROR", "Помилка бази даних"),
        _ => (StatusCodes.Status500InternalServerError, "SERVER_ERROR", "Внутрішня помилка сервера")
    };
    var problem = new ProblemDetails { Status = status, Title = title };
    problem.Extensions["code"] = code;
    if (exception is SqlException sql)
        problem.Extensions["sqlErrorNumber"] = sql.Number;
    context.Response.StatusCode = status;
    context.Response.ContentType = "application/problem+json";
    await context.Response.WriteAsJsonAsync(problem);
}));

app.UseSwagger();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/swagger/v1/swagger.json", "Shop REST API v1");
    o.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.List);
    o.EnableTryItOutByDefault();
    o.DisplayRequestDuration();
    o.DefaultModelsExpandDepth(-1);
});
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

// ---------- 1. Виведення інформації з таблиць ----------
var data = app.MapGroup("/api").WithTags("1. Перегляд даних (пов'язані таблиці)");

data.MapGet("/departments", async (Db db) =>
{
    await using var c = await db.OpenAsync();
    return Results.Ok(await c.QueryAsync<Department>("SELECT DEPT_ID, NAME, INFO FROM Departments ORDER BY DEPT_ID"));
}).WithSummary("Список відділів");

data.MapGet("/departments/{id:int}", async (int id, Db db) =>
{
    await using var c = await db.OpenAsync();
    using var multi = await c.QueryMultipleAsync(
        @"SELECT DEPT_ID, NAME, INFO FROM Departments WHERE DEPT_ID = @id;
          SELECT WORKERS_ID, NAME, ADDRESS, DEPT_ID, INFORMATION FROM Workers WHERE DEPT_ID = @id ORDER BY WORKERS_ID;
          SELECT GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION FROM Goods WHERE DEPT_ID = @id ORDER BY GOOD_ID;",
        new { id });
    var department = await multi.ReadSingleOrDefaultAsync<Department>();
    if (department is null) return Results.NotFound(new { message = $"Відділ № {id} не знайдено" });
    var workers = (await multi.ReadAsync<Worker>()).ToList();
    var goods = (await multi.ReadAsync<Good>()).ToList();
    return Results.Ok(new DepartmentDetails(department, workers, goods));
}).WithSummary("Відділ з працівниками та товарами")
  .WithDescription("Інформація з трьох пов'язаних таблиць (Departments, Workers, Goods) на одній сторінці без дублювання даних відділу.");

data.MapGet("/goods", async (decimal? deptId, Db db) =>
{
    await using var c = await db.OpenAsync();
    return Results.Ok(await c.QueryAsync<GoodListItem>(
        @"SELECT g.GOOD_ID, g.NAME, g.PRICE, g.QUANTITY, g.PRODUCER, g.DEPT_ID, d.NAME AS DEPT_NAME, g.DESCRIPTION
          FROM Goods g LEFT JOIN Departments d ON d.DEPT_ID = g.DEPT_ID
          WHERE @deptId IS NULL OR g.DEPT_ID = @deptId
          ORDER BY g.GOOD_ID", new { deptId }));
}).WithSummary("Список товарів (за потреби – лише заданого відділу)");

data.MapGet("/goods/{id:int}", async (int id, Db db) =>
{
    await using var c = await db.OpenAsync();
    using var multi = await c.QueryMultipleAsync(
        @"SELECT GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION FROM Goods WHERE GOOD_ID = @id;
          SELECT d.DEPT_ID, d.NAME, d.INFO FROM Departments d JOIN Goods g ON g.DEPT_ID = d.DEPT_ID WHERE g.GOOD_ID = @id;
          SELECT SALE_ID, CHECK_NO, GOOD_ID, DATE_SALE, QUANTITY FROM Sales WHERE GOOD_ID = @id ORDER BY DATE_SALE, SALE_ID;",
        new { id });
    var good = await multi.ReadSingleOrDefaultAsync<Good>();
    if (good is null) return Results.NotFound(new { message = $"Товар № {id} не знайдено" });
    var department = await multi.ReadSingleOrDefaultAsync<Department>();
    var sales = (await multi.ReadAsync<Sale>()).ToList();
    return Results.Ok(new GoodDetails(good, department, sales, sales.Sum(s => s.Quantity ?? 0)));
}).WithSummary("Докладна інформація про товар та всі його продажі")
  .WithDescription("Дані товару та його відділу повертаються один раз, а продажі – окремим списком (без дублювання).");

data.MapGet("/sales", async (Db db) =>
{
    await using var c = await db.OpenAsync();
    return Results.Ok(await c.QueryAsync<Sale>("SELECT SALE_ID, CHECK_NO, GOOD_ID, DATE_SALE, QUANTITY FROM Sales ORDER BY SALE_ID"));
}).WithSummary("Список продажів");

data.MapGet("/workers", async (Db db) =>
{
    await using var c = await db.OpenAsync();
    return Results.Ok(await c.QueryAsync<Worker>("SELECT WORKERS_ID, NAME, ADDRESS, DEPT_ID, INFORMATION FROM Workers ORDER BY WORKERS_ID"));
}).WithSummary("Список працівників");

// ---------- 2. Виконання збережених процедур ----------
var procs = app.MapGroup("/api").WithTags("2. Збережені процедури");

procs.MapPost("/departments", async (NewDepartment body, Db db) =>
{
    if (string.IsNullOrWhiteSpace(body.Name))
        return Results.BadRequest(new { message = "Назва відділу обов'язкова" });
    var result = await db.ExecProcedureAsync("dbo.usp_insert_depd", new { new_name = body.Name, new_info = body.Info });
    await using var c = await db.OpenAsync();
    var created = await c.QueryFirstAsync<Department>("SELECT TOP 1 DEPT_ID, NAME, INFO FROM Departments ORDER BY DEPT_ID DESC");
    return Results.Created($"/api/departments/{created.DeptId}", result with { Data = created });
}).WithSummary("Додати відділ (процедура usp_insert_depd)");

procs.MapPost("/sales", async (NewSale body, Db db) =>
{
    var result = await db.ExecProcedureAsync("dbo.usr_ins_sale",
        new { GoodId = body.GoodId, Check_no = body.CheckNo, Quantity = body.Quantity });
    await using var c = await db.OpenAsync();
    var rows = await c.QueryAsync<Sale>(
        "SELECT SALE_ID, CHECK_NO, GOOD_ID, DATE_SALE, QUANTITY FROM Sales WHERE CHECK_NO = @CheckNo AND GOOD_ID = @GoodId",
        new { body.CheckNo, body.GoodId });
    return Results.Ok(result with { Data = rows });
}).WithSummary("Оформити купівлю товару (процедура usr_ins_sale)")
  .WithDescription("Повідомлення процедури (PRINT) повертаються в полі messages, наприклад, якщо товару не існує.");

procs.MapDelete("/producers/{producer}/sales", async (string producer, Db db) =>
{
    var result = await db.ExecProcedureAsync("dbo.usp_delete_sales_by_producer", new { Producer = producer });
    return Results.Ok(result);
}).WithSummary("Видалити продажі товарів виробника (процедура usp_delete_sales_by_producer)")
  .WithDescription("Завдання 17 лабораторної роботи №1. Увага: процедура справді видаляє записи про продажі.");

// ---------- 4. Користувацькі винятки ----------
procs.MapPost("/goods", async (NewGood body, Db db) =>
{
    var result = await db.ExecProcedureAsync(
        "dbo.usp_add_good",
        new { name = body.Name, price = body.Price, quantity = body.Quantity, producer = body.Producer, dept_id = body.DeptId, description = body.Description },
        async connection =>
        {
            // Імітація дати для тригера, який забороняє додавати товари у вихідні (лабораторна №2).
            if (body.TestNow is { } testNow)
                await connection.ExecuteAsync("EXEC sp_set_session_context @key = N'TestNow', @value = @value",
                    new { value = testNow });
        });
    await using var c = await db.OpenAsync();
    var created = await c.QueryFirstAsync<Good>(
        "SELECT TOP 1 GOOD_ID, NAME, PRICE, QUANTITY, PRODUCER, DEPT_ID, DESCRIPTION FROM Goods ORDER BY GOOD_ID DESC");
    return Results.Created($"/api/goods/{created.GoodId}", result with { Data = created });
}).WithSummary("Додати товар (процедура usp_add_good) – демонстрація обробки винятків")
  .WithDescription("Процедура генерує користувацькі винятки THROW 51001–51004 (400 Bad Request), а тригер таблиці Goods – " +
                   "помилку 50000 під час додавання у вихідні (409 Conflict). Поле testNow дозволяє імітувати будній день.");

// ---------- 3. Скалярні та табличні функції ----------
var funcs = app.MapGroup("/api/functions").WithTags("3. Функції");

funcs.MapGet("/less-than-avg", async (Db db) =>
{
    await using var c = await db.OpenAsync();
    var count = await c.ExecuteScalarAsync<int>("SELECT dbo.LESS_THAN_AVG()");
    return Results.Ok(new { function = "LESS_THAN_AVG", result = count });
}).WithSummary("Скалярна функція LESS_THAN_AVG: кількість товарів дешевших за середню ціну");

funcs.MapGet("/count-goods", async (decimal price, Db db) =>
{
    await using var c = await db.OpenAsync();
    var count = await c.ExecuteScalarAsync<int>("SELECT dbo.count_goods(@price)", new { price });
    return Results.Ok(new { function = "count_goods", price, result = count });
}).WithSummary("Скалярна функція count_goods: кількість товарів дешевших за вказану ціну");

funcs.MapGet("/cheapest-goods", async (DateOnly date, decimal deptId, Db db) =>
{
    await using var c = await db.OpenAsync();
    var rows = await c.QueryAsync<CheapestGood>(
        "SELECT GOOD_NAME AS GoodName, PRICE AS Price, PRODUCER AS Producer FROM dbo.fn_cheapest_goods(@date, @deptId)",
        new { date, deptId });
    return Results.Ok(rows);
}).WithSummary("Таблична функція fn_cheapest_goods: найдешевші товари, реалізовані у вказану дату у відділі (завдання 8)");

funcs.MapGet("/workers", async (int i, double k, Db db) =>
{
    await using var c = await db.OpenAsync();
    var rows = await c.QueryAsync<WorkerByStep>(
        "SELECT id AS Id, worker AS Worker, dept AS Dept, info AS Info, dept_sales AS DeptSales FROM dbo.fn_workers_ith(@i, @k)",
        new { i, k });
    return Results.Ok(rows);
}).WithSummary("Таблична функція fn_workers_ith: кожен i-й працівник відділів із сумою продажів менше k (практична №3)");

app.Run();
