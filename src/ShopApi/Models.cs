namespace ShopApi;

public record Department(decimal DeptId, string? Name, string? Info);

public record Worker(int WorkersId, string? Name, string? Address, decimal? DeptId, string? Information);

public record Good(int GoodId, string? Name, double? Price, int? Quantity, string? Producer, decimal? DeptId, string? Description);

public record GoodListItem(int GoodId, string? Name, double? Price, int? Quantity, string? Producer, decimal? DeptId, string? DeptName, string? Description);

public record Sale(int SaleId, int CheckNo, int GoodId, DateOnly DateSale, int? Quantity);

/// <summary>Докладна інформація про товар: дані товару й відділу наведено один раз, продажі – списком.</summary>
public record GoodDetails(Good Good, Department? Department, IReadOnlyList<Sale> Sales, int TotalSold);

/// <summary>Докладна інформація про відділ: працівники та товари відділу.</summary>
public record DepartmentDetails(Department Department, IReadOnlyList<Worker> Workers, IReadOnlyList<Good> Goods);

public record NewDepartment(string Name, string? Info);

public record NewSale(int GoodId, int CheckNo, int Quantity);

/// <param name="TestNow">Необов'язково: імітована дата для перевірки тригера, який забороняє додавати товари у вихідні.</param>
public record NewGood(string Name, double Price, int Quantity, string? Producer, decimal DeptId, string? Description, DateTime? TestNow);

public record ProcedureResult(string Procedure, IReadOnlyList<string> Messages, object? Data = null);

public record CheapestGood(string? GoodName, double? Price, string? Producer);

public record WorkerByStep(int Id, string? Worker, string? Dept, string? Info, decimal? DeptSales);
