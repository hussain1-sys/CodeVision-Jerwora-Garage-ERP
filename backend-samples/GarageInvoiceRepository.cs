
using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace CarRent.Api.Repositories;

public sealed class GarageInvoiceRepository
{
    private readonly string _connectionString;

    public GarageInvoiceRepository(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("CarRentDatabase")
            ?? throw new InvalidOperationException(
                "CarRentDatabase connection string is missing.");
    }


private static async Task AddLedgerPostingAsync(
    SqlConnection connection,
    SqlTransaction transaction,
    DateTime postingDate,
    string invoiceNo,
    decimal ledgerId,
    decimal debit,
    decimal credit,
    decimal salesMasterId,
    CancellationToken cancellationToken)
{
    await using var command = new SqlCommand(
        "dbo.LedgerPostingAdd",
        connection,
        transaction);

    command.CommandType = CommandType.StoredProcedure;

    command.Parameters.Add(
        "@date", SqlDbType.DateTime).Value = postingDate;

    command.Parameters.Add(
        "@voucherTypeId", SqlDbType.Decimal).Value = 19m;

    command.Parameters.Add(
        "@voucherNo", SqlDbType.VarChar, -1).Value = invoiceNo;

    command.Parameters.Add(
        "@ledgerId", SqlDbType.Decimal).Value = ledgerId;

    command.Parameters.Add(
        "@debit", SqlDbType.VarChar, -1).Value =
            debit.ToString(
                "0.000",
                System.Globalization.CultureInfo.InvariantCulture);

    command.Parameters.Add(
        "@credit", SqlDbType.VarChar, -1).Value =
            credit.ToString(
                "0.000",
                System.Globalization.CultureInfo.InvariantCulture);

    command.Parameters.Add(
        "@detailsId", SqlDbType.Decimal).Value = salesMasterId;

    command.Parameters.Add(
        "@yearId", SqlDbType.Decimal).Value = 1m;

    command.Parameters.Add(
        "@invoiceNo", SqlDbType.VarChar, -1).Value = invoiceNo;

    command.Parameters.Add(
        "@chequeNo", SqlDbType.VarChar, -1).Value = "";

    command.Parameters.Add(
        "@chequeDate", SqlDbType.DateTime).Value = postingDate;

    command.Parameters.Add(
        "@extra1", SqlDbType.VarChar, -1).Value =
            "Garage Maintenance Invoice";

    command.Parameters.Add(
        "@extra2", SqlDbType.VarChar, -1).Value = "";

    await command.ExecuteNonQueryAsync(cancellationToken);
}


private static async Task AddSalesDetailsAsync(
    SqlConnection connection,
    SqlTransaction transaction,
    decimal salesMasterId,
    decimal amount,
    CancellationToken cancellationToken)
{
    await using var command = new SqlCommand(
        "dbo.SalesDetailsAdd",
        connection,
        transaction);

    command.CommandType = CommandType.StoredProcedure;

    void Add(string name, SqlDbType type, object value)
    {
        command.Parameters.Add(name, type).Value = value;
    }

    Add("@salesMasterId", SqlDbType.Decimal, salesMasterId);
    Add("@deliveryNoteDetailsId", SqlDbType.Decimal, 0m);
    Add("@orderDetailsId", SqlDbType.Decimal, 0m);
    Add("@quotationDetailsId", SqlDbType.Decimal, 0m);

    Add("@productId", SqlDbType.Decimal, 393m);
    Add("@qty", SqlDbType.Decimal, 1m);
    Add("@rate", SqlDbType.Decimal, amount);
    Add("@unitId", SqlDbType.Decimal, 1m);
    Add("@unitConversionId", SqlDbType.Decimal, 0m);

    Add("@discount", SqlDbType.Decimal, 0m);
    Add("@taxId", SqlDbType.Decimal, 0m);
    Add("@batchId", SqlDbType.Decimal, 0m);
    Add("@godownId", SqlDbType.Decimal, 0m);
    Add("@rackId", SqlDbType.Decimal, 0m);

    Add("@taxAmount", SqlDbType.Decimal, 0m);
    Add("@grossAmount", SqlDbType.Decimal, amount);
    Add("@netAmount", SqlDbType.Decimal, amount);
    Add("@amount", SqlDbType.Decimal, amount);

    Add("@slNo", SqlDbType.Int, 1);
    Add("@extraDate", SqlDbType.DateTime, DateTime.Now);
    Add("@extra1", SqlDbType.VarChar, "");
    Add("@extra2", SqlDbType.VarChar, "");

    Add("@ExtraPrice", SqlDbType.Decimal, 0m);
    Add("@DiscountId", SqlDbType.Int, 0);
    Add("@DiscountDesc", SqlDbType.NVarChar, "");

    await command.ExecuteNonQueryAsync(cancellationToken);
}




private static async Task<decimal> AddSalesMasterAsync(
    SqlConnection connection,
    SqlTransaction transaction,
    long jobCardId,
    decimal customerLedgerId,
    string customerName,
    decimal amount,
    CancellationToken cancellationToken)
{
    string invoiceNo = $"GAR-{jobCardId:D6}";
    DateTime invoiceDate = DateTime.Now;

    const string financialYearSql = """
        SELECT financialYearId
        FROM dbo.tbl_FinancialYear
        WHERE @InvoiceDate >= fromDate
          AND @InvoiceDate < DATEADD(DAY, 1, toDate);
        """;

    decimal financialYearId;

    await using (var yearCommand = new SqlCommand(
        financialYearSql, connection, transaction))
    {
        yearCommand.Parameters.Add(
            "@InvoiceDate", SqlDbType.DateTime).Value = invoiceDate;

        var yearResult = await yearCommand.ExecuteScalarAsync(
            cancellationToken);

        if (yearResult is null || yearResult == DBNull.Value)
            throw new InvalidOperationException(
                $"No financial year found for {invoiceDate:yyyy-MM-dd}.");

        financialYearId = Convert.ToDecimal(yearResult);
    }

    await using var command = new SqlCommand(
        "dbo.SalesMasterAdd",
        connection,
        transaction);

    command.CommandType = CommandType.StoredProcedure;

    void Add(string name, SqlDbType type, object value)
    {
        command.Parameters.Add(name, type).Value = value;
    }

    Add("@voucherNo", SqlDbType.VarChar, invoiceNo);
    Add("@invoiceNo", SqlDbType.VarChar, invoiceNo);
    Add("@voucherTypeId", SqlDbType.Decimal, 19m);
    Add("@suffixPrefixId", SqlDbType.Decimal, 0m);
    Add("@date", SqlDbType.DateTime, invoiceDate);
    Add("@creditPeriod", SqlDbType.Int, 0);
    Add("@ledgerId", SqlDbType.Decimal, customerLedgerId);
    Add("@pricinglevelId", SqlDbType.Decimal, 0m);
    Add("@employeeId", SqlDbType.Decimal, 0m);
    Add("@salesAccount", SqlDbType.Decimal, 5m);
    Add("@deliveryNoteMasterId", SqlDbType.Decimal, 0m);
    Add("@orderMasterId", SqlDbType.Decimal, 0m);

    Add("@narration", SqlDbType.VarChar,
        $"Garage maintenance - Job Card #{jobCardId}");

    Add("@customerName", SqlDbType.VarChar, customerName);
    Add("@exchangeRateId", SqlDbType.Decimal, 0m);
    Add("@taxAmount", SqlDbType.Decimal, 0m);
    Add("@additionalCost", SqlDbType.Decimal, 0m);
    Add("@billDiscount", SqlDbType.Decimal, 0m);
    Add("@grandTotal", SqlDbType.Decimal, amount);
    Add("@totalAmount", SqlDbType.Decimal, amount);
    Add("@userId", SqlDbType.Decimal, 1m);
    Add("@lrNo", SqlDbType.VarChar, "");
    Add("@transportationCompany", SqlDbType.VarChar, "");
    Add("@quotationMasterId", SqlDbType.Decimal, 0m);
    Add("@POS", SqlDbType.Bit, false);
    Add("@counterId", SqlDbType.Decimal, 0m);
    Add("@financialYearId", SqlDbType.Decimal, financialYearId);
    Add("@extraDate", SqlDbType.DateTime, DateTime.Now);
    Add("@extra1", SqlDbType.VarChar, "");
    Add("@extra2", SqlDbType.VarChar, "");
    Add("@ShiftId", SqlDbType.Int, 0);
    Add("@TenderedAmount", SqlDbType.Decimal, 0m);
    Add("@ChnageAmount", SqlDbType.Decimal, 0m);
    Add("@CardNo", SqlDbType.NVarChar, "");
    Add("@SalesType", SqlDbType.NVarChar, "Credit");
    Add("@PaymentMode", SqlDbType.NVarChar, "Credit");
    Add("@CashAmount", SqlDbType.Decimal, 0m);
    Add("@CardAmount", SqlDbType.Decimal, 0m);
    Add("@BalanceDue", SqlDbType.Decimal, amount);

    var result = await command.ExecuteScalarAsync(
        cancellationToken);

    if (result == null || result == DBNull.Value)
    {
        throw new InvalidOperationException(
            "SalesMasterAdd did not return a SalesMasterId.");
    }

    return Convert.ToDecimal(result);
}


public async Task<decimal> IssueInvoiceAndCloseAsync(
    long jobCardId,
    CancellationToken cancellationToken = default)
{
    if (jobCardId <= 0)
        throw new ArgumentOutOfRangeException(nameof(jobCardId));

    string invoiceNo = $"GAR-{jobCardId:D6}";
    DateTime invoiceDate = DateTime.Now;

    string operationId = $"GARAGE-JOBCARD-{jobCardId}";

    await using var connection =
        new SqlConnection(_connectionString);

    await connection.OpenAsync(cancellationToken);

    await using var transaction =
        (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

    try
    {
        const string selectSql = """
            SELECT
                j.Status,
                j.SalesMasterId,
                j.NetAmount,
                j.TaxAmount,
                j.DiscountAmount,
                v.CustomerLedgerId,
                a.ledgerName AS CustomerName
            FROM dbo.GarageJobCards j WITH (UPDLOCK, HOLDLOCK)
            INNER JOIN dbo.GarageVehicleReceptions r
                ON r.ReceptionId = j.ReceptionId
            INNER JOIN dbo.GarageVehicles v
                ON v.GarageVehicleId = r.GarageVehicleId
            INNER JOIN dbo.tbl_AccountLedger a
                ON a.ledgerId = v.CustomerLedgerId
            WHERE j.JobCardId = @JobCardId;
            """;

        decimal amount;
        decimal customerLedgerId;
        string customerName;

        await using (var command =
            new SqlCommand(selectSql, connection, transaction))
        {
            command.Parameters.Add(
                "@JobCardId", SqlDbType.BigInt).Value = jobCardId;

            await using var reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
                throw new InvalidOperationException(
                    "Job Card not found.");

            if (!reader.IsDBNull(
                reader.GetOrdinal("SalesMasterId")))
                throw new InvalidOperationException(
                    "Invoice already issued for this Job Card.");

            string status = reader.GetString(
                reader.GetOrdinal("Status"));

            if (status == "Closed")
                throw new InvalidOperationException(
                    "Job Card is already closed.");

            amount = reader.GetDecimal(
                reader.GetOrdinal("NetAmount"));

            decimal taxAmount = reader.GetDecimal(
                reader.GetOrdinal("TaxAmount"));

            decimal discountAmount = reader.GetDecimal(
                reader.GetOrdinal("DiscountAmount"));

            if (amount <= 0)
                throw new InvalidOperationException(
                    "Invoice amount must be greater than zero.");

            // Tax and discount integration is not implemented yet.
            if (taxAmount != 0 || discountAmount != 0)
                throw new InvalidOperationException(
                    "Tax or discount requires invoice integration.");

            customerLedgerId = reader.GetDecimal(
                reader.GetOrdinal("CustomerLedgerId"));

            customerName = reader.GetString(
                reader.GetOrdinal("CustomerName"));
        }

        // Prevent an existing invoice number or operation ID
        // from being reused.
        const string duplicateSql = """
            SELECT COUNT(1)
            FROM dbo.tbl_SalesMaster WITH (UPDLOCK, HOLDLOCK)
            WHERE clientOperationId = @OperationId
               OR invoiceNo = @InvoiceNo
               OR voucherNo = @InvoiceNo;
            """;

        await using (var duplicateCommand =
            new SqlCommand(duplicateSql, connection, transaction))
        {
            duplicateCommand.Parameters.Add(
                "@OperationId", SqlDbType.NVarChar, 200)
                .Value = operationId;

            duplicateCommand.Parameters.Add(
                "@InvoiceNo", SqlDbType.VarChar, -1)
                .Value = invoiceNo;

            var duplicateCount = Convert.ToInt32(
                await duplicateCommand.ExecuteScalarAsync(
                    cancellationToken));

            if (duplicateCount > 0)
                throw new InvalidOperationException(
                    "Invoice number or operation ID already exists.");
        }

        decimal salesMasterId = await AddSalesMasterAsync(
            connection,
            transaction,
            jobCardId,
            customerLedgerId,
            customerName,
            amount,
            cancellationToken);

        const string operationSql = """
            UPDATE dbo.tbl_SalesMaster
            SET clientOperationId = @OperationId
            WHERE salesMasterId = @SalesMasterId;
            """;

        await using (var command =
            new SqlCommand(operationSql, connection, transaction))
        {
            command.Parameters.Add(
                "@OperationId", SqlDbType.NVarChar, 200)
                .Value = operationId;

            command.Parameters.Add(
                "@SalesMasterId", SqlDbType.Decimal)
                .Value = salesMasterId;

            if (await command.ExecuteNonQueryAsync(
                cancellationToken) != 1)
                throw new InvalidOperationException(
                    "Failed to set invoice operation ID.");
        }

        await AddSalesDetailsAsync(
            connection,
            transaction,
            salesMasterId,
            amount,
            cancellationToken);

        DateTime postingDate = DateTime.Now;

        // Debit customer: amount owed.
        await AddLedgerPostingAsync(
            connection,
            transaction,
            postingDate,
            invoiceNo,
            customerLedgerId,
            amount,
            0m,
            salesMasterId,
            cancellationToken);

        // Credit service revenue.
        await AddLedgerPostingAsync(
            connection,
            transaction,
            postingDate,
            invoiceNo,
            5m,
            0m,
            amount,
            salesMasterId,
            cancellationToken);

        const string closeSql = """
            UPDATE dbo.GarageJobCards
            SET
                SalesMasterId = @SalesMasterId,
                Status = 'Closed'
            WHERE JobCardId = @JobCardId
              AND Status <> 'Closed'
              AND SalesMasterId IS NULL;
            """;

        await using (var command =
            new SqlCommand(closeSql, connection, transaction))
        {
            command.Parameters.Add(
                "@JobCardId", SqlDbType.BigInt)
                .Value = jobCardId;

            command.Parameters.Add(
                "@SalesMasterId", SqlDbType.Decimal)
                .Value = salesMasterId;

            if (await command.ExecuteNonQueryAsync(
                cancellationToken) != 1)
                throw new InvalidOperationException(
                    "Failed to close Job Card.");
        }

        await transaction.CommitAsync(cancellationToken);

        return salesMasterId;
    }
    catch
    {
        try
        {
            await transaction.RollbackAsync(
                CancellationToken.None);
        }
        catch
        {
            // Preserve original exception.
        }

        throw;
    }
}





    public async Task<GarageInvoicePreparationResult>
        PrepareInvoiceAsync(
            long jobCardId,
            CancellationToken cancellationToken = default)
    {
        if (jobCardId <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(jobCardId));
        }

        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        try
        {
            const string sql = """
                SELECT
                    j.JobCardId,
                    j.Status,
                    j.SalesMasterId,
                    j.NetAmount,
                    v.CustomerLedgerId
                FROM dbo.GarageJobCards j WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.GarageVehicleReceptions r
                    ON r.ReceptionId = j.ReceptionId
                INNER JOIN dbo.GarageVehicles v
                    ON v.GarageVehicleId = r.GarageVehicleId
                WHERE j.JobCardId = @JobCardId;
                """;

            await using var command =
                new SqlCommand(sql, connection, transaction);

            command.Parameters.Add(
    "@detailsId", SqlDbType.Decimal).Value = 0m;

            await using var reader =
                await command.ExecuteReaderAsync(
                    cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new InvalidOperationException(
                    "Job Card not found.");
            }

            var status = reader.GetString(
                reader.GetOrdinal("Status"));

            var salesMasterIndex =
                reader.GetOrdinal("SalesMasterId");

            if (!reader.IsDBNull(salesMasterIndex))
            {
                throw new InvalidOperationException(
                    "Invoice already issued for this Job Card.");
            }

            if (status == "Closed")
            {
                throw new InvalidOperationException(
                    "Job Card is already closed.");
            }

            var amount = reader.GetDecimal(
                reader.GetOrdinal("NetAmount"));

            var customerLedgerId = reader.GetDecimal(
                reader.GetOrdinal("CustomerLedgerId"));

            if (amount <= 0)
            {
                throw new InvalidOperationException(
                    "Invoice amount must be greater than zero.");
            }

            var result = new GarageInvoicePreparationResult(
                jobCardId,
                customerLedgerId,
                amount,
                $"GAR-{jobCardId:D6}",
                $"GARAGE-JOBCARD-{jobCardId}");

            await reader.CloseAsync();

            // Preparation only: no invoice or ledger records are written.
            await transaction.RollbackAsync(cancellationToken);

            return result;
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);
            }
            catch
            {
                // Preserve the original exception.
            }

            throw;
        }
    }
}



public sealed record GarageInvoicePreparationResult(
    long JobCardId,
    decimal CustomerLedgerId,
    decimal Amount,
    string InvoiceNo,
    string ClientOperationId);



