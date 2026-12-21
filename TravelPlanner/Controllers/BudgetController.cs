using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Requests;
using TravelPlanner.Service;
using Microsoft.AspNetCore.Authorization;
using TravelPlanner.Filters;

namespace TravelPlanner.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BudgetController : ControllerBase
{
    private readonly IBudgetService _budgetService;
    private readonly SettlementService _settlementService;
    private readonly SummaryService _summaryService;

    public BudgetController(
        IBudgetService budgetService,
        SettlementService settlementService,
        SummaryService summaryService)
    {
        _budgetService = budgetService;
        _settlementService = settlementService;
        _summaryService = summaryService;
    }

    [Authorize]
    [TypeFilter(typeof(TripCodeMemberFilter))]
    [HttpPost("limits")]
    public async Task<IActionResult> SetLimitsAsync(
        [FromBody] SetBudgetLimitsRequest request)
    {
        var result = await _budgetService.SetLimitsAsync(
            request.TripCode,
            request.CategoryLimits);

        if (!result.TripFound)
        {
            return NotFound(new { error = "Trip not found" });
        }

        if (result.ValidationError is not null)
        {
            return BadRequest(new { error = result.ValidationError });
        }

        return Ok(new { message = "Budget limits set" });
    }

    [Authorize]
    [TypeFilter(typeof(TripCodeMemberFilter))]
    [HttpPost("expense")]
    public async Task<IActionResult> AddExpenseAsync(
        [FromBody] AddExpenseRequest request)
    {
        var error = await _budgetService.AddExpenseAsync(
            request.TripCode,
            request.Amount,
            request.Category,
            request.ParticipantId);

        if (error is not null)
        {
            return BadRequest(new { error });
        }

        return Ok(new { message = "Expense added" });
    }

    [Authorize]
    [TypeFilter(typeof(TripCodeMemberFilter))]
    [HttpGet("summary")]
    public async Task<IActionResult> GetSummaryAsync(string tripCode)
    {
        var summary = await _budgetService.GetSummaryAsync(tripCode);

        if (summary is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return Ok(summary);
    }
    
    [Authorize]
    [TypeFilter(typeof(TripCodeMemberFilter))]
    [HttpGet("settlement")]
    public async Task<IActionResult> GetSettlementAsync(string tripCode)
    {
        var settlements = await _settlementService.GetSettlementAsync(tripCode);

        if (settlements is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return Ok(settlements);
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet("export/{tripId}")]
    public async Task<IActionResult> ExportSummaryAsync(Guid tripId)
    {
        var pdfBytes = await _summaryService.ExportSummaryAsync(tripId);

        if (pdfBytes is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return File(pdfBytes, "application/pdf", $"trip-summary-{tripId}.pdf");
    }
}
