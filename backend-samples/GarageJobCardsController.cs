
using System;
using System.Threading;
using System.Threading.Tasks;
using CarRent.Api.Models;
using CarRent.Api.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace CarRent.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/garage-job-cards")]
public sealed class GarageJobCardsController : ControllerBase
{
   
 private readonly GarageJobCardRepository _repository;
    private readonly ILogger<GarageJobCardsController> _logger;
private readonly UnifiedGarageJobCardRepository _unifiedRepository;

private readonly GarageInvoiceRepository _invoiceRepository;

   public GarageJobCardsController(
    GarageJobCardRepository repository,
    GarageInvoiceRepository invoiceRepository,
    UnifiedGarageJobCardRepository unifiedRepository,
    ILogger<GarageJobCardsController> logger)
{
    _repository = repository;
    _invoiceRepository = invoiceRepository;
    _unifiedRepository = unifiedRepository;
    _logger = logger;
}


// POST: api/v1/garage-job-cards/create-with-customer-vehicle
[HttpPost("create-with-customer-vehicle")]
public async Task<IActionResult> CreateWithCustomerVehicle(
    [FromBody] CreateUnifiedGarageJobCardRequest request,
    CancellationToken cancellationToken)
{
    if (request.CustomerLedgerId is null &&
        string.IsNullOrWhiteSpace(request.CustomerName))
    {
        return BadRequest(new
        {
            message = "Customer name or existing customer ID is required."
        });
    }

    if (request.GarageVehicleId is null &&
        string.IsNullOrWhiteSpace(request.PlateNumber))
    {
        return BadRequest(new
        {
            message = "Plate number or existing vehicle ID is required."
        });
    }

    if (string.IsNullOrWhiteSpace(request.CustomerComplaint))
    {
        return BadRequest(new
        {
            message = "Customer complaint is required."
        });
    }

    try
    {
        var result = await _unifiedRepository.CreateAsync(
            request,
            cancellationToken);

        return Ok(result);
    }
    catch (ArgumentException ex)
    {
        return BadRequest(new
        {
            message = ex.Message
        });
    }
    catch (InvalidOperationException ex)
    {
        return BadRequest(new
        {
            message = ex.Message
        });
    }
    catch (SqlException ex)
    {
        _logger.LogError(
            ex,
            "Database error while creating unified garage job card.");

        return StatusCode(500, new
        {
            message = "Database error while creating job card."
        });
    }
}


    // GET: api/v1/garage-job-cards
    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken)
    {
        var result = await _repository.GetAllAsync(
            cancellationToken);

        return Ok(result);
    }

    // GET: api/v1/garage-job-cards/1
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(
        long id,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            return BadRequest(new
            {
                message = "Invalid Job Card ID."
            });
        }

        var jobCard = await _repository.GetByIdAsync(
            id,
            cancellationToken);

        if (jobCard is null)
        {
            return NotFound(new
            {
                message = "Job Card not found."
            });
        }

        return Ok(jobCard);
    }

    // POST: api/v1/garage-job-cards
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateGarageJobCardRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ReceptionId <= 0)
        {
            return BadRequest(new
            {
                message = "Valid Reception ID is required."
            });
        }

        var receptionExists =
            await _repository.ReceptionExistsAsync(
                request.ReceptionId,
                cancellationToken);

        if (!receptionExists)
        {
            return BadRequest(new
            {
                message = "Vehicle reception does not exist."
            });
        }

        try
        {
            var jobCardId = await _repository.CreateAsync(
                request,
                cancellationToken);

            _logger.LogInformation(
                "Garage Job Card {JobCardId} created for Reception {ReceptionId}",
                jobCardId,
                request.ReceptionId);

            return CreatedAtAction(
                nameof(GetById),
                new { id = jobCardId },
                new CreateGarageJobCardResponse
                {
                    JobCardId = jobCardId,
                    Message = "Job Card created successfully."
                });
        }
        catch (SqlException ex) when (
            ex.Number == 547 ||
            ex.Number == 2601 ||
            ex.Number == 2627)
        {
            _logger.LogWarning(
                ex,
                "Job Card creation rejected for Reception {ReceptionId}",
                request.ReceptionId);

            return Conflict(new
            {
                message = "Job Card could not be created because of a database constraint."
            });
        }
    }

// PUT: api/v1/garage-job-cards/1/maintenance-costs
[HttpPut("{id:long}/maintenance-costs")]
public async Task<IActionResult> UpdateMaintenanceCosts(
    long id,
    [FromBody] UpdateMaintenanceCostsRequest request,
    CancellationToken cancellationToken)
{
    if (id <= 0)
    {
        return BadRequest(new
        {
            message = "Invalid Job Card ID."
        });
    }

    if (request == null ||
        request.MaintenanceCosts < 0 ||
        request.MaintenanceCosts > 999999999999999.999m)
    {
        return BadRequest(new
        {
            message = "Invalid maintenance costs."
        });
    }

    var existing = await _repository.GetByIdAsync(
        id,
        cancellationToken);

    if (existing == null)
    {
        return NotFound(new
        {
            message = "Job Card not found."
        });
    }

    if (existing.Status == "Closed")
    {
        return Conflict(new
        {
            message = "Closed Job Cards cannot be modified."
        });
    }

    if (request.MaintenanceCosts < existing.DiscountAmount)
    {
        return BadRequest(new
        {
            message = "Maintenance costs cannot be less than the discount."
        });
    }

    var updated = await _repository.UpdateMaintenanceCostsAsync(
        id,
        request.MaintenanceCosts,
        cancellationToken);

    if (!updated)
    {
        return Conflict(new
        {
            message = "Maintenance costs could not be updated."
        });
    }

    var jobCard = await _repository.GetByIdAsync(
        id,
        cancellationToken);

    return Ok(new
    {
        jobCardId = id,
        maintenanceCosts = jobCard!.LaborTotal + jobCard.PartsTotal,
        netAmount = jobCard.NetAmount,
        message = "Maintenance costs updated successfully."
    });
}


    // PUT: api/v1/garage-job-cards/1/status
    [HttpPut("{id:long}/status")]



public async Task<IActionResult> UpdateStatus(
    long id,
    [FromBody] UpdateGarageJobCardStatusRequest request,
    CancellationToken cancellationToken)
{
    if (id <= 0)
    {
        return BadRequest(new
        {
            message = "Invalid Job Card ID."
        });
    }

    if (request == null ||
        string.IsNullOrWhiteSpace(request.Status))
    {
        return BadRequest(new
        {
            message = "Status is required."
        });
    }

    var status = request.Status.Trim();

    
if (status == "Closed")
{
    return Conflict(new
    {
        message = "To close a Job Card, issue its invoice first."
    });
}

if (status != "Open" && status != "Parts")
{
    return BadRequest(new
    {
        message = "Invalid status. Allowed: Open, Parts."
    });
}


    var existing = await _repository.GetByIdAsync(
        id,
        cancellationToken);

    if (existing == null)
    {
        return NotFound(new
        {
            message = "Job Card not found."
        });
    }

    if (existing.Status == "Closed")
    {
        return Conflict(new
        {
            message = "Closed Job Cards cannot be modified."
        });
    }

    var updated = await _repository.UpdateStatusAsync(
        id,
        status,
        cancellationToken);

    if (!updated)
    {
        return Conflict(new
        {
            message = "Job Card status could not be updated. It may have been closed."
        });
    }

    _logger.LogInformation(
        "Garage Job Card {JobCardId} status updated to {Status}",
        id,
        status);

       return Ok(new
    {
        jobCardId = id,
        status,
        message = "Job Card status updated successfully."
    });
}
// GET: api/v1/garage-job-cards/5/invoice
[HttpGet("{id:long}/invoice")]
public async Task<IActionResult> GetGarageInvoice(
    long id,
    CancellationToken cancellationToken)
{
    if (id <= 0)
    {
        return BadRequest(new
        {
            message = "Invalid Job Card ID."
        });
    }

    var job = await _repository.GetByIdAsync(
        id,
        cancellationToken);

    if (job is null)
    {
        return NotFound(new
        {
            message = "Job Card not found."
        });
    }

    if (job.SalesMasterId is null)
    {
        return NotFound(new
        {
            message = "No invoice has been issued for this Job Card."
        });
    }

    return Ok(new
    {
        jobCardId = job.JobCardId,
        salesMasterId = job.SalesMasterId,
        invoiceNo = $"GAR-{job.JobCardId:D6}",

        customerName = job.CustomerName,
        plateNumber = job.PlateNumber,

        description = job.Description,
        customerComplaint = job.CustomerComplaint,

        laborTotal = job.LaborTotal,
        partsTotal = job.PartsTotal,
        discountAmount = job.DiscountAmount,
        taxAmount = job.TaxAmount,
        netAmount = job.NetAmount,

        jobCardDate = job.JobCardDate,
        status = job.Status,

        paymentMode = "Credit"
    });
}


[HttpPost("{id:long}/issue-invoice-and-close")]
public async Task<IActionResult> IssueInvoiceAndClose(
    long id,
    CancellationToken cancellationToken)
{
    if (id <= 0)
    {
        return BadRequest(new
        {
            message = "Invalid Job Card ID."
        });
    }

    try
    {
        decimal salesMasterId =
            await _invoiceRepository.IssueInvoiceAndCloseAsync(
                id,
                cancellationToken);

        _logger.LogInformation(
            "Garage Job Card {JobCardId} invoiced and closed. SalesMasterId: {SalesMasterId}",
            id,
            salesMasterId);

        return Ok(new
        {
            jobCardId = id,
            salesMasterId,
            invoiceNo = $"GAR-{id:D6}",
            status = "Closed",
            paymentMode = "Credit",
            message = "Invoice issued and Job Card closed successfully."
        });
    }
    catch (InvalidOperationException ex)
    {
        _logger.LogWarning(
            ex,
            "Garage invoice rejected for Job Card {JobCardId}",
            id);

        return Conflict(new
        {
            message = ex.Message
        });
    }
    catch (SqlException ex) when (
        ex.Number == 2601 ||
        ex.Number == 2627)
    {
        _logger.LogWarning(
            ex,
            "Duplicate garage invoice for Job Card {JobCardId}",
            id);

        return Conflict(new
        {
            message = "Invoice already exists or a duplicate operation was detected."
        });
    }
}




}

