using Arraigo.Api.Infrastructure;
using Arraigo.Application;
using Arraigo.Application.Alerts;
using Arraigo.Application.Dashboard;
using Arraigo.Application.Documents;
using Arraigo.Application.Orders;
using Arraigo.Application.Review;
using Arraigo.Application.Rules;
using Arraigo.Application.Suppliers;
using Arraigo.Domain;
using Arraigo.Infrastructure.Identity;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Arraigo.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public Task<AuthResponse> Login(LoginRequest request) => auth.LoginAsync(request);

    [HttpPost("register-proveedor")]
    [EnableRateLimiting("login")]
    public Task<AuthResponse> RegisterSupplier(RegisterSupplierRequest request) => auth.RegisterSupplierAsync(request);
}

/// <summary>Endpoints of the logged-in supplier. Every query is scoped to the caller's own organization.</summary>
[ApiController]
[Route("api/v1/me")]
[Authorize(Roles = Roles.Supplier)]
public sealed class MeController(HttpCurrentUser user, SupplierService suppliers, DocumentService documents) : ControllerBase
{
    [HttpGet("proveedor")]
    public Task<SupplierProfileDto> GetProfile(CancellationToken ct) => suppliers.GetProfileAsync(user.RequireOrganization(), ct);

    [HttpPut("proveedor")]
    public Task<SupplierProfileDto> UpdateProfile(UpdateSupplierProfileRequest request, CancellationToken ct) =>
        suppliers.UpdateProfileAsync(user.RequireOrganization(), request, ct);

    [HttpPost("documentos")]
    [EnableRateLimiting("upload")]
    [RequestSizeLimit(FileInspector.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<DocumentSummaryDto>> Upload([FromForm] DocumentType tipo, IFormFile archivo, CancellationToken ct)
    {
        await using var stream = archivo.OpenReadStream();
        var created = await documents.UploadAsync(user.RequireOrganization(), tipo, stream, archivo.FileName, archivo.Length, ct);
        return CreatedAtAction(nameof(GetDocument), new { id = created.Id }, created);
    }

    [HttpGet("documentos")]
    public Task<IReadOnlyList<DocumentSummaryDto>> ListDocuments(CancellationToken ct) =>
        documents.ListAsync(user.RequireOrganization(), ct);

    [HttpGet("documentos/{id:guid}")]
    public Task<DocumentDetailDto> GetDocument(Guid id, CancellationToken ct) => documents.GetAsync(id, user.RequireOrganization(), ct);

    [HttpGet("documentos/{id:guid}/archivo")]
    public async Task<IActionResult> GetFile(Guid id, CancellationToken ct)
    {
        var (content, type, name) = await documents.OpenFileAsync(id, user.RequireOrganization(), ct);
        return File(content, type, name);
    }

    [HttpGet("evaluaciones")]
    public Task<IReadOnlyList<EvaluationDto>> Evaluations(CancellationToken ct) =>
        suppliers.LatestEvaluationsAsync(user.RequireOrganization(), ct);
}

[ApiController]
[Route("api/v1")]
[Authorize(Roles = $"{Roles.Mining},{Roles.Admin}")]
public sealed class MiningController(
    HttpCurrentUser user,
    DashboardService dashboard,
    SupplierService suppliers,
    PurchaseOrderService orders,
    AlertService alerts,
    DocumentService documents) : ControllerBase
{
    [HttpGet("proyectos")]
    [Authorize(Roles = Roles.Mining)]
    public Task<IReadOnlyList<ProjectDto>> Projects(CancellationToken ct) => dashboard.ListProjectsAsync(user.RequireOrganization(), ct);

    [HttpGet("proyectos/{id:guid}/tablero")]
    [Authorize(Roles = Roles.Mining)]
    public Task<DashboardDto> Dashboard(Guid id, [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct) =>
        dashboard.GetAsync(id, user.RequireOrganization(), desde, hasta, ct);

    [HttpGet("proyectos/{id:guid}/ordenes")]
    [Authorize(Roles = Roles.Mining)]
    public Task<PagedResult<PurchaseOrderDto>> Orders(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 50,
        CancellationToken ct = default) => orders.ListAsync(id, user.RequireOrganization(), page, pageSize, ct);

    [HttpPost("proyectos/{id:guid}/ordenes/import")]
    [Authorize(Roles = Roles.Mining)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ImportResultDto> ImportOrders(Guid id, IFormFile archivo, CancellationToken ct)
    {
        await using var stream = archivo.OpenReadStream();
        return await orders.ImportCsvAsync(id, user.RequireOrganization(), stream, ct);
    }

    [HttpGet("proveedores")]
    public Task<PagedResult<SupplierListItemDto>> Suppliers([FromQuery] Regime? regimen, [FromQuery] bool? esLocal,
        [FromQuery] string? departamento, [FromQuery] SupplierCategory? categoria, [FromQuery] string? q,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        suppliers.ListAsync(new SupplierQuery(regimen, esLocal, departamento, categoria, q, page, pageSize), ct);

    [HttpGet("proveedores/{id:guid}")]
    public Task<SupplierDetailDto> Supplier(Guid id, CancellationToken ct) => suppliers.GetDetailAsync(id, ct);

    [HttpGet("documentos/{id:guid}")]
    public Task<DocumentDetailDto> Document(Guid id, CancellationToken ct) => documents.GetAsync(id, null, ct);

    [HttpGet("documentos/{id:guid}/archivo")]
    public async Task<IActionResult> DocumentFile(Guid id, CancellationToken ct)
    {
        var (content, type, name) = await documents.OpenFileAsync(id, null, ct);
        return File(content, type, name);
    }

    [HttpGet("alertas/vencimientos")]
    public Task<IReadOnlyList<ExpiryAlertDto>> Expiring(CancellationToken ct) => alerts.ExpiringAsync(ct);
}

[ApiController]
[Route("api/v1")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminController(HttpCurrentUser user, ReviewService review, IRuleEvaluator rules) : ControllerBase
{
    [HttpGet("revision/documentos")]
    public Task<IReadOnlyList<DocumentSummaryWithSupplierDto>> Queue(CancellationToken ct) => review.QueueAsync(ct);

    [HttpPut("revision/documentos/{id:guid}")]
    public Task<DocumentDetailDto> Review(Guid id, ReviewRequest request, CancellationToken ct) =>
        review.ReviewAsync(id, request, user.UserId, ct);

    [HttpGet("reglas")]
    public IEnumerable<RuleSetSummaryDto> RuleSets() => rules.RuleSets.Select(s =>
        new RuleSetSummaryDto(s.Regime, s.Version, s.ValidFrom, s.ValidTo, s.Source, s.Notes, s.Rules.Count));

    [HttpGet("reglas/{regimen}/{version}")]
    public ActionResult<RuleSetDefinition> RuleSet(Regime regimen, string version) =>
        rules.RuleSets.FirstOrDefault(s => s.Regime == regimen && s.Version == version) is { } set ? set : NotFound();

    [HttpPost("proveedores/{id:guid}/reevaluar")]
    public Task<IReadOnlyList<EvaluationDto>> Reassess(Guid id, CancellationToken ct) => review.ReassessAsync(id, user.UserId, ct);
}
