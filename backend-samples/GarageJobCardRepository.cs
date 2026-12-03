
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using CarRent.Api.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CarRent.Api.Repositories;

public sealed class GarageJobCardRepository
{
    private readonly string _connectionString;

    public GarageJobCardRepository(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("CarRentDatabase")
            ?? throw new InvalidOperationException(
                "CarRentDatabase connection string is missing.");
    }

    private SqlConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }

        private const string SelectQuery = """
        SELECT
            j.JobCardId,
            j.ReceptionId,
            j.JobCardDate,
            j.Description,
            j.Priority,
            j.Status,
            j.EstimatedCompletionDate,
            j.LaborTotal,
            j.PartsTotal,
            j.DiscountAmount,
            j.TaxAmount,
            j.NetAmount,
            j.SalesMasterId,
            j.Notes,
            j.CreatedAt,
            r.GarageVehicleId,
            v.PlateNumber,
            a.ledgerName AS CustomerName,
            r.CustomerComplaint
        FROM dbo.GarageJobCards j
        INNER JOIN dbo.GarageVehicleReceptions r
            ON r.ReceptionId = j.ReceptionId
        INNER JOIN dbo.GarageVehicles v
            ON v.GarageVehicleId = r.GarageVehicleId
        LEFT JOIN dbo.tbl_AccountLedger a
            ON a.ledgerId = v.CustomerLedgerId
        """;

    public async Task<List<GarageJobCardDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var result = new List<GarageJobCardDto>();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            SelectQuery + " ORDER BY j.JobCardId DESC",
            connection);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(Map(reader));
        }

        return result;
    }

    public async Task<GarageJobCardDto?> GetByIdAsync(
        long jobCardId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            SelectQuery + " WHERE j.JobCardId = @JobCardId",
            connection);

        command.Parameters.Add("@JobCardId", SqlDbType.BigInt)
            .Value = jobCardId;

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        if (await reader.ReadAsync(cancellationToken))
        {
            return Map(reader);
        }

        return null;
    }

  
public async Task<bool> ReceptionExistsAsync(
    long receptionId,
    CancellationToken cancellationToken = default)
{
    const string sql =
        "SELECT COUNT(1) " +
        "FROM dbo.GarageVehicleReceptions " +
        "WHERE ReceptionId = @ReceptionId;";

    await using var connection = CreateConnection();
    await connection.OpenAsync(cancellationToken);

    await using var command = new SqlCommand(sql, connection);

    command.Parameters.Add(
        "@ReceptionId",
        SqlDbType.BigInt).Value = receptionId;

    var result = await command.ExecuteScalarAsync(
        cancellationToken);

    return Convert.ToInt32(result) > 0;
}

    public async Task<long> CreateAsync(
        CreateGarageJobCardRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.GarageJobCards
            (
                ReceptionId,
                Description,
                Priority,
                EstimatedCompletionDate,
                Notes
            )
            OUTPUT INSERTED.JobCardId
            VALUES
            (
                @ReceptionId,
                @Description,
                @Priority,
                @EstimatedCompletionDate,
                @Notes
            );
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@ReceptionId", SqlDbType.BigInt)
            .Value = request.ReceptionId;

        command.Parameters.Add("@Description", SqlDbType.NVarChar, -1)
            .Value = (object?)request.Description ?? DBNull.Value;

        command.Parameters.Add("@Priority", SqlDbType.NVarChar, 20)
            .Value = request.Priority;

        command.Parameters.Add(
            "@EstimatedCompletionDate",
            SqlDbType.DateTime2
        ).Value =
            (object?)request.EstimatedCompletionDate ?? DBNull.Value;

        command.Parameters.Add("@Notes", SqlDbType.NVarChar, -1)
            .Value = (object?)request.Notes ?? DBNull.Value;

        var result =
            await command.ExecuteScalarAsync(cancellationToken);

        return Convert.ToInt64(result);
    }

public async Task<bool> UpdateMaintenanceCostsAsync(
    long jobCardId,
    decimal maintenanceCosts,
    CancellationToken cancellationToken = default)
{
    if (jobCardId <= 0 || maintenanceCosts < 0)
    {
        return false;
    }

    const string sql = """
        UPDATE dbo.GarageJobCards
        SET
            LaborTotal = @MaintenanceCosts,
            PartsTotal = 0
        WHERE JobCardId = @JobCardId
          AND Status <> 'Closed'
          AND @MaintenanceCosts >= DiscountAmount;
        """;

    await using var connection = CreateConnection();
    await connection.OpenAsync(cancellationToken);

    await using var command = new SqlCommand(sql, connection);

    command.Parameters.Add(
        "@JobCardId",
        SqlDbType.BigInt).Value = jobCardId;

    var amountParameter = command.Parameters.Add(
        "@MaintenanceCosts",
        SqlDbType.Decimal);

    amountParameter.Precision = 18;
    amountParameter.Scale = 3;
    amountParameter.Value = maintenanceCosts;

    var affected = await command.ExecuteNonQueryAsync(
        cancellationToken);

    return affected > 0;
}

    public async Task<bool> UpdateStatusAsync(
        long jobCardId,
        string status,
        CancellationToken cancellationToken = default)
    {
                const string sql =
            "UPDATE dbo.GarageJobCards " +
            "SET Status = @Status " +
            "WHERE JobCardId = @JobCardId " +
            "AND Status <> 'Closed' " +
            "AND @Status IN ('Open', 'Parts') " +
            "AND SalesMasterId IS NULL;";

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(sql, connection);

        command.Parameters.Add("@JobCardId", SqlDbType.BigInt)
            .Value = jobCardId;

        command.Parameters.Add("@Status", SqlDbType.NVarChar, 30)
            .Value = status;

        var affected =
            await command.ExecuteNonQueryAsync(cancellationToken);

        return affected > 0;
    }

    private static GarageJobCardDto Map(SqlDataReader reader)
    {
        return new GarageJobCardDto
        {
            JobCardId = reader.GetInt64(
                reader.GetOrdinal("JobCardId")),

            ReceptionId = reader.GetInt64(
                reader.GetOrdinal("ReceptionId")),

            JobCardDate = reader.GetDateTime(
                reader.GetOrdinal("JobCardDate")),

            Description = GetString(reader, "Description"),

            Priority = GetString(reader, "Priority") ?? "Normal",

            Status = GetString(reader, "Status") ?? "Open",

            EstimatedCompletionDate =
                GetNullableDate(reader, "EstimatedCompletionDate"),

            LaborTotal = reader.GetDecimal(
                reader.GetOrdinal("LaborTotal")),

            PartsTotal = reader.GetDecimal(
                reader.GetOrdinal("PartsTotal")),

            DiscountAmount = reader.GetDecimal(
                reader.GetOrdinal("DiscountAmount")),

            TaxAmount = reader.GetDecimal(
                reader.GetOrdinal("TaxAmount")),

            NetAmount = reader.GetDecimal(
                reader.GetOrdinal("NetAmount")),

SalesMasterId = reader.IsDBNull(
    reader.GetOrdinal("SalesMasterId"))
        ? null
        : reader.GetDecimal(
            reader.GetOrdinal("SalesMasterId")),

            Notes = GetString(reader, "Notes"),

            CreatedAt = reader.GetDateTime(
                reader.GetOrdinal("CreatedAt")),

            GarageVehicleId = reader.GetInt64(
                reader.GetOrdinal("GarageVehicleId")),

            PlateNumber = GetString(reader, "PlateNumber"),

            CustomerName = GetString(reader, "CustomerName"),

            CustomerComplaint =
                GetString(reader, "CustomerComplaint")
        };
    }

    private static string? GetString(
        SqlDataReader reader,
        string column)
    {
        var index = reader.GetOrdinal(column);

        return reader.IsDBNull(index)
            ? null
            : reader.GetString(index);
    }

    private static DateTime? GetNullableDate(
        SqlDataReader reader,
        string column)
    {
        var index = reader.GetOrdinal(column);

        return reader.IsDBNull(index)
            ? null
            : reader.GetDateTime(index);
    }

}
