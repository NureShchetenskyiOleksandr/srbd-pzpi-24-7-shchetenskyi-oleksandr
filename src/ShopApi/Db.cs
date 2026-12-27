using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;

namespace ShopApi;

/// <summary>Доступ до бази даних Shop (лабораторні роботи №1–2).</summary>
public sealed class Db
{
    private readonly string _connectionString;

    public Db(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Shop")
            ?? throw new InvalidOperationException("Не задано рядок підключення ConnectionStrings:Shop");
    }

    public async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }

    /// <summary>Виконує збережену процедуру й збирає повідомлення PRINT, які вона виводить.</summary>
    public async Task<ProcedureResult> ExecProcedureAsync(string name, object parameters, Func<SqlConnection, Task>? beforeExec = null)
    {
        await using var connection = await OpenAsync();
        var messages = new List<string>();
        connection.InfoMessage += (_, e) => messages.Add(e.Message);
        if (beforeExec is not null)
            await beforeExec(connection);
        await connection.ExecuteAsync(name, parameters, commandType: CommandType.StoredProcedure);
        return new ProcedureResult(name, messages);
    }
}

public sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        parameter.DbType = DbType.Date;
        parameter.Value = value.ToDateTime(TimeOnly.MinValue);
    }

    public override DateOnly Parse(object value) => value switch
    {
        DateTime dt => DateOnly.FromDateTime(dt),
        _ => DateOnly.FromDateTime(Convert.ToDateTime(value))
    };
}
