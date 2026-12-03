using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using CarRent.Api.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CarRent.Api.Repositories;

public sealed class UnifiedGarageJobCardRepository
{
    private readonly string _connectionString;

    public UnifiedGarageJobCardRepository(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("CarRentDatabase")
            ?? throw new InvalidOperationException(
                "CarRentDatabase connection string is missing.");
    }

    public async Task<CreateUnifiedGarageJobCardResponse> CreateAsync(
        CreateUnifiedGarageJobCardRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            var customerId = await ResolveCustomerAsync(
                connection, transaction, request, cancellationToken);

            var vehicleId = await ResolveVehicleAsync(
                connection, transaction, customerId, request,
                cancellationToken);

            var receptionId = await CreateReceptionAsync(
                connection, transaction, vehicleId, request,
                cancellationToken);

            var jobCardId = await CreateJobCardAsync(
                connection, transaction, receptionId, request,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new CreateUnifiedGarageJobCardResponse
            {
                CustomerLedgerId = customerId,
                GarageVehicleId = vehicleId,
                ReceptionId = receptionId,
                JobCardId = jobCardId,
                Message = "Job Card created successfully."
            };
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task<decimal> ResolveCustomerAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CreateUnifiedGarageJobCardRequest request,
        CancellationToken ct)
    {
        if (request.CustomerLedgerId is > 0)
        {
            await using var check = new SqlCommand("""
                SELECT COUNT(1)
                FROM dbo.tbl_AccountLedger
                WHERE ledgerId = @Id
                  AND accountGroupId = 26;
                """, connection, transaction);

            AddDecimalId(check, "@Id", request.CustomerLedgerId.Value);

            if (Convert.ToInt32(
                await check.ExecuteScalarAsync(ct)) == 0)
            {
                throw new InvalidOperationException(
                    "Selected customer does not exist.");
            }

            return request.CustomerLedgerId.Value;
        }

        if (string.IsNullOrWhiteSpace(request.CustomerName))
        {
            throw new ArgumentException(
                "Customer name is required.");
        }

        // Reuse an existing customer only when the mobile
        // number identifies exactly one customer.
        if (!string.IsNullOrWhiteSpace(request.CustomerMobile))
        {
            await using var lookup = new SqlCommand("""
                SELECT ledgerId
                FROM dbo.tbl_AccountLedger
                WHERE accountGroupId = 26
                  AND LTRIM(RTRIM(ISNULL(mobile, ''))) = @Mobile;
                """, connection, transaction);

            lookup.Parameters.Add("@Mobile", SqlDbType.VarChar, 50)
                .Value = request.CustomerMobile.Trim();

            var matches = new System.Collections.Generic.List<decimal>();

            await using (var reader =
                await lookup.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                    matches.Add(Convert.ToDecimal(reader[0]));
            }

            if (matches.Count > 1)
                throw new InvalidOperationException(
                    "Multiple customers have this mobile number. Select the customer explicitly.");

            if (matches.Count == 1)
                return matches[0];
        }

        await using var command = new SqlCommand(
            "dbo.AccountLedgerAddWithIdentity",
            connection,
            transaction)
        {
            CommandType = CommandType.StoredProcedure
        };

        command.Parameters.Add("@accountGroupId", SqlDbType.Decimal)
            .Value = 26m;

        AddText(command, "@ledgerName", request.CustomerName);
        AddDecimal(command, "@openingBalance", 0m, 18, 5);
        AddText(command, "@crOrDr", "Dr");
        AddText(command, "@narration", "");
        AddText(command, "@mailingName", request.CustomerName);
        AddText(command, "@address", request.CustomerAddress);
        command.Parameters.Add("@isDefault", SqlDbType.Bit).Value = false;
        AddText(command, "@phone", request.CustomerPhone);
        AddText(command, "@mobile", request.CustomerMobile);
        AddText(command, "@email", request.CustomerEmail);

        command.Parameters.Add("@creditPeriod", SqlDbType.Int).Value = 0;
        AddDecimal(command, "@creditLimit", 0m, 18, 5);
        AddDecimal(command, "@pricinglevelId", 1m, 18, 0);
        command.Parameters.Add("@billByBill", SqlDbType.Bit).Value = true;

        foreach (var name in new[]
        {
            "@tin", "@cst", "@pan", "@bankAccountNumber",
            "@branchName", "@branchCode", "@extra1", "@extra2"
        })
            AddText(command, name, "");

        AddDecimal(command, "@routeId", 1m, 18, 0);
        AddDecimal(command, "@areaId", 1m, 18, 0);

        command.Parameters.Add("@extraDate", SqlDbType.DateTime)
            .Value = DateTime.UtcNow;

        var result = await command.ExecuteScalarAsync(ct);

        var id = Convert.ToDecimal(result);

        if (id <= 0)
            throw new InvalidOperationException(
                "Customer creation did not return a valid ID.");

        return id;
    }

    private static async Task<long> ResolveVehicleAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        decimal customerId,
        CreateUnifiedGarageJobCardRequest request,
        CancellationToken ct)
    {
        if (request.GarageVehicleId is > 0)
        {
            await using var check = new SqlCommand("""
                SELECT COUNT(1)
                FROM dbo.GarageVehicles
                WHERE GarageVehicleId = @VehicleId
                  AND CustomerLedgerId = @CustomerId
                  AND IsActive = 1;
                """, connection, transaction);

            check.Parameters.Add("@VehicleId", SqlDbType.BigInt)
                .Value = request.GarageVehicleId.Value;

            AddDecimalId(check, "@CustomerId", customerId);

            if (Convert.ToInt32(
                await check.ExecuteScalarAsync(ct)) == 0)
            {
                throw new InvalidOperationException(
                    "Selected vehicle does not belong to this customer.");
            }

            return request.GarageVehicleId.Value;
        }

        var plate = request.PlateNumber?.Trim();

        if (string.IsNullOrWhiteSpace(plate))
            throw new ArgumentException("Plate number is required.");

        // Prevent silently assigning a matching plate to
        // a different customer.
        await using (var lookup = new SqlCommand("""
            SELECT GarageVehicleId, CustomerLedgerId
            FROM dbo.GarageVehicles
            WHERE IsActive = 1
              AND UPPER(LTRIM(RTRIM(PlateNumber))) = UPPER(@Plate);
            """, connection, transaction))
        {
            lookup.Parameters.Add("@Plate", SqlDbType.NVarChar, 30)
                .Value = plate;

            var matches = new System.Collections.Generic.List<
                (long VehicleId, decimal CustomerId)>();

            await using (var reader =
                await lookup.ExecuteReaderAsync(ct))
            {
                while (await reader.ReadAsync(ct))
                    matches.Add((
                        Convert.ToInt64(reader[0]),
                        Convert.ToDecimal(reader[1])));
            }

            if (matches.Count > 1)
                throw new InvalidOperationException(
                    "Multiple vehicles have this plate. Select the vehicle explicitly.");

            if (matches.Count == 1)
            {
                if (matches[0].CustomerId != customerId)
                    throw new InvalidOperationException(
                        "This plate is registered to another customer. Review vehicle ownership.");

                return matches[0].VehicleId;
            }
        }

        await using var insert = new SqlCommand("""
            INSERT INTO dbo.GarageVehicles
            (
                CustomerLedgerId, PlateNumber, VIN, Make, Model,
                ModelYear, Color, OdometerKm, FuelLevel, Status, Notes
            )
            OUTPUT INSERTED.GarageVehicleId
            VALUES
            (
                @CustomerId, @Plate, @VIN, @Make, @Model,
                @ModelYear, @Color, @OdometerKm, @FuelLevel,
                'Available', NULL
            );
            """, connection, transaction);

        AddDecimalId(insert, "@CustomerId", customerId);

        insert.Parameters.Add("@Plate", SqlDbType.NVarChar, 30)
            .Value = plate;

        AddText(insert, "@VIN", request.VIN, 50, true);
        AddText(insert, "@Make", request.Make, 100, true);
        AddText(insert, "@Model", request.Model, 100, true);

        insert.Parameters.Add("@ModelYear", SqlDbType.Int)
            .Value = (object?)request.ModelYear ?? DBNull.Value;

        AddText(insert, "@Color", request.Color, 50, true);

        AddDecimalNullable(
            insert, "@OdometerKm", request.OdometerKm, 18, 2);

        AddText(insert, "@FuelLevel", request.FuelLevel, 30, true);

        return Convert.ToInt64(
            await insert.ExecuteScalarAsync(ct));
    }

    private static async Task<long> CreateReceptionAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long vehicleId,
        CreateUnifiedGarageJobCardRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerComplaint))
            throw new ArgumentException(
                "Customer complaint is required.");

        await using var command = new SqlCommand("""
            INSERT INTO dbo.GarageVehicleReceptions
            (
                GarageVehicleId, ReceptionDate, OdometerKm,
                FuelLevel, CustomerComplaint, ExteriorCondition,
                InteriorCondition, Belongings, Notes
            )
            OUTPUT INSERTED.ReceptionId
            VALUES
            (
                @VehicleId, @ReceptionDate, @OdometerKm,
                @FuelLevel, @Complaint, @Exterior,
                @Interior, @Belongings, NULL
            );
            """, connection, transaction);

        command.Parameters.Add("@VehicleId", SqlDbType.BigInt)
            .Value = vehicleId;

        command.Parameters.Add("@ReceptionDate", SqlDbType.DateTime2)
            .Value = request.ReceptionDate ?? DateTime.UtcNow;

        AddDecimalNullable(
            command, "@OdometerKm", request.OdometerKm, 18, 2);

        AddText(command, "@FuelLevel", request.FuelLevel, 30, true);
        AddText(command, "@Complaint", request.CustomerComplaint, -1);
        AddText(command, "@Exterior", request.ExteriorCondition, 100, true);
        AddText(command, "@Interior", request.InteriorCondition, 100, true);
        AddText(command, "@Belongings", request.Belongings, -1, true);

        return Convert.ToInt64(
            await command.ExecuteScalarAsync(ct));
    }

    private static async Task<long> CreateJobCardAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long receptionId,
        CreateUnifiedGarageJobCardRequest request,
        CancellationToken ct)
    {
        await using var command = new SqlCommand("""
            INSERT INTO dbo.GarageJobCards
            (
                ReceptionId, Description, Priority,
                EstimatedCompletionDate, Notes
            )
            OUTPUT INSERTED.JobCardId
            VALUES
            (
                @ReceptionId, @Description, @Priority,
                @EstimatedCompletionDate, @Notes
            );
            """, connection, transaction);

        command.Parameters.Add("@ReceptionId", SqlDbType.BigInt)
            .Value = receptionId;

        AddText(command, "@Description", request.Description, -1, true);
        AddText(command, "@Priority", request.Priority, 20);

        command.Parameters.Add(
            "@EstimatedCompletionDate", SqlDbType.DateTime2)
            .Value =
                (object?)request.EstimatedCompletionDate ?? DBNull.Value;

        AddText(command, "@Notes", request.Notes, -1, true);

        return Convert.ToInt64(
            await command.ExecuteScalarAsync(ct));
    }

    private static void AddDecimalId(
        SqlCommand command, string name, decimal value)
    {
        AddDecimal(command, name, value, 18, 0);
    }

    private static void AddDecimal(
        SqlCommand command, string name, decimal value,
        byte precision, byte scale)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = precision;
        parameter.Scale = scale;
        parameter.Value = value;
    }

    private static void AddDecimalNullable(
        SqlCommand command, string name, decimal? value,
        byte precision, byte scale)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = precision;
        parameter.Scale = scale;
        parameter.Value = (object?)value ?? DBNull.Value;
    }

    private static void AddText(
        SqlCommand command,
        string name,
        string? value,
        int size = -1,
        bool nullable = false)
    {
        command.Parameters.Add(name,
            SqlDbType.NVarChar,
            size).Value =
            nullable && string.IsNullOrWhiteSpace(value)
                ? DBNull.Value
                : (object?)value?.Trim() ?? "";
    }
}