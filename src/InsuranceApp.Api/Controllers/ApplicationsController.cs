using InsuranceApp.Api.Extensions;
using InsuranceApp.Application.Applications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace InsuranceApp.Api.Controllers;

[ApiController]
[Route("api/applications")]
[Authorize]
[Produces("application/json")]
[Tags("Applications")]
public sealed class ApplicationsController(IApplicationService applications) : ControllerBase
{
    /// <summary>Create an insurance application.</summary>
    /// <remarks>
    /// Mandatory: applicationNumber (unique, max 50), customerName (max 200), productCode (max 50),
    /// premium (greater than 0, at most 2 decimals). Status is always Submitted on create.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<ApplicationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateApplicationRequest request, CancellationToken ct)
    {
        var result = await applications.CreateAsync(request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value.Id }, result.Value)
            : this.ToProblem(result.Error!);
    }

    /// <summary>List applications, paginated.</summary>
    /// <remarks>Filter by status, sort by creation date. Returns { data, page, pageSize, totalCount, totalPages }.</remarks>
    [HttpGet]
    [ProducesResponseType<PagedResponse<ApplicationResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAll([FromQuery] ApplicationListQuery query, CancellationToken ct)
    {
        var result = await applications.GetPagedAsync(query, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>Get one application.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await applications.GetByIdAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>Update an application.</summary>
    /// <remarks>
    /// Same fields as create, plus optional status. Allowed status changes:
    /// Submitted → Underwriting or Rejected; Underwriting → Approved or Rejected. Approved and Rejected are final.
    /// </remarks>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ApplicationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, UpdateApplicationRequest request, CancellationToken ct)
    {
        var result = await applications.UpdateAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    /// <summary>Delete an application and its images.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await applications.DeleteAsync(id, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result.Error!);
    }
}
