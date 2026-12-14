using Arraigo.Api.Infrastructure;
using Arraigo.Application;
using Arraigo.Application.Admin;
using Arraigo.Application.Alerts;
using Arraigo.Application.Dashboard;
using Arraigo.Application.Documents;
using Arraigo.Application.Insights;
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
public sealed class AuthController(AuthService auth, HttpCurrentUser currentUser, IConfiguration config, IHostEnvironment env) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<AuthResponse> Login(LoginRequest request)
    {
        var result = await auth.LoginAsync(request);
        Response.Cookies.Append(AuthCookies.TokenName, result.Token, AuthCookies.Build(HttpContext, config, env, result.ExpiresAt));
        return result;
    }

    [HttpPost("register-proveedor")]
    [EnableRateLimiting("login")]
    public async Task<AuthResponse> RegisterSupplier(RegisterSupplierRequest request)
    {
        var result = await auth.RegisterSupplierAsync(request);
        Response.Cookies.Append(AuthCookies.TokenName, result.Token, AuthCookies.Build(HttpContext, config, env, result.ExpiresAt));
        return result;
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(AuthCookies.TokenName, AuthCookies.Build(HttpContext, config, env));
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public SessionInfoDto Me() =>
        new(currentUser.Email, currentUser.DisplayName, currentUser.Role, currentUser.OrganizationId, currentUser.ExpiresAt);
}

/// <summary>Endpoints of the logged-in supplier. Every query is scoped to the caller's own organization.</summary>
[ApiController]
[Route("api/v1/me")]
[Authorize(Roles = Roles.Supplier)]
public sealed class MeController(HttpCurrentUser user, SupplierService suppliers, DocumentService documents, LocalityGapService gaps)
    : ControllerBase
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

    /// <summary>What is missing to qualify as local under each regime, rule by rule.</summary>
    [HttpGet("brecha")]
    public Task<IReadOnlyList<RegimeGapDto>> Gap(CancellationToken ct) => gaps.GetAsync(user.RequireOrganization(), ct);
}

[ApiController]
[Route("api/v1")]
[Authorize(Roles = $"{Roles.Mining},{Roles.Admin}")]
public sealed class MiningController(
    HttpCurrentUser user,
    DashboardService dashboard,
    SupplierService suppliers,
    PurchaseOrderService orders,
    ExchangeRateService exchangeRates,
    AlertService alerts,
    DocumentService documents,
    LocalityGapService gaps) : ControllerBase
{
    [HttpGet("proyectos")]
    [Authorize(Roles = Roles.Mining)]
    public Task<IReadOnlyList<ProjectDto>> Projects(CancellationToken ct) => dashboard.ListProjectsAsync(user.RequireOrganization(), ct);

    [HttpGet("proyectos/{id:guid}/tablero")]
    [Authorize(Roles = Roles.Mining)]
    public Task<DashboardDto> Dashboard(Guid id, [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta,
        [FromQuery] string? moneda, CancellationToken ct) =>
        dashboard.GetAsync(id, user.RequireOrganization(), desde, hasta, moneda, ct);

    [HttpGet("proyectos/{id:guid}/tablero/export")]
    [Authorize(Roles = Roles.Mining)]
    public async Task<IActionResult> ExportDashboard(Guid id, [FromQuery] string formato = "pdf", [FromQuery] DateOnly? desde = null,
        [FromQuery] DateOnly? hasta = null, [FromQuery] string? moneda = null, CancellationToken ct = default)
    {
        var (content, type, name) = await dashboard.ExportAsync(id, user.RequireOrganization(), formato, desde, hasta, moneda, ct);
        return File(content, type, name);
    }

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

    [HttpGet("tipos-cambio")]
    public Task<IReadOnlyList<ExchangeRateDto>> ExchangeRates(CancellationToken ct) => exchangeRates.ListAsync(ct);

    [HttpGet("proveedores")]
    public Task<PagedResult<SupplierListItemDto>> Suppliers([FromQuery] Regime? regimen, [FromQuery] bool? esLocal,
        [FromQuery] string? departamento, [FromQuery] SupplierCategory? categoria, [FromQuery] string? q,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        suppliers.ListAsync(new SupplierQuery(regimen, esLocal, departamento, categoria, q, page, pageSize), ct);

    [HttpGet("proveedores/{id:guid}")]
    public Task<SupplierDetailDto> Supplier(Guid id, CancellationToken ct) => suppliers.GetDetailAsync(id, ct);

    [HttpGet("proveedores/{id:guid}/brecha")]
    public Task<IReadOnlyList<RegimeGapDto>> SupplierGap(Guid id, CancellationToken ct) => gaps.GetAsync(id, ct);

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
public sealed class AdminController(
    HttpCurrentUser user,
    ReviewService review,
    ReprominService repromin,
    AdminService admin,
    ExchangeRateService exchangeRates,
    IRuleEvaluator rules,
    RegulatorySimulator simulator,
    RiskSignalService signals) : ControllerBase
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

    /// <summary>Re-evaluates every supplier under a modified rule set. Read-only: stored evaluations do not change.</summary>
    [HttpPost("reglas/simulaciones")]
    public Task<SimulationResultDto> Simulate(SimulationRequest request, CancellationToken ct) => simulator.RunAsync(request, ct);

    [HttpGet("senales")]
    public Task<IReadOnlyList<RiskSignalDto>> Signals(CancellationToken ct) => signals.ListAsync(null, ct);

    [HttpGet("proveedores/{id:guid}/senales")]
    public Task<IReadOnlyList<RiskSignalDto>> SupplierSignals(Guid id, CancellationToken ct) => signals.ListAsync(id, ct);

    [HttpPost("proveedores/{id:guid}/reevaluar")]
    public Task<IReadOnlyList<EvaluationDto>> Reassess(Guid id, CancellationToken ct) => review.ReassessAsync(id, user.UserId, ct);

    [HttpPost("repromin/import")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ReprominImportResultDto> ImportRepromin(IFormFile archivo, CancellationToken ct)
    {
        await using var stream = archivo.OpenReadStream();
        return await repromin.ImportCsvAsync(stream, user.UserId, ct);
    }

    [HttpPut("proveedores/{id:guid}/repromin")]
    public Task<IReadOnlyList<EvaluationDto>> UpdateRepromin(Guid id, UpdateReprominRequest request, CancellationToken ct) =>
        repromin.UpdateSupplierAsync(id, request, user.UserId, ct);

    [HttpPost("tipos-cambio")]
    public Task<ExchangeRateDto> UpsertExchangeRate(UpsertExchangeRateRequest request, CancellationToken ct) =>
        exchangeRates.UpsertAsync(request, user.UserId, ct);

    [HttpGet("auditoria")]
    public Task<PagedResult<AuditEntryDto>> Audit([FromQuery] string? entidad, [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        admin.ListAuditAsync(entidad, desde, hasta, page, pageSize, ct);

    [HttpGet("admin/mineras")]
    public Task<IReadOnlyList<MiningCompanyDto>> MiningCompanies(CancellationToken ct) => admin.ListMiningCompaniesAsync(ct);

    [HttpPost("admin/mineras")]
    public async Task<ActionResult<MiningCompanyDto>> CreateMiningCompany(CreateMiningCompanyRequest request, CancellationToken ct)
    {
        var created = await admin.CreateMiningCompanyAsync(request, user.UserId, ct);
        return Created($"/api/v1/admin/mineras/{created.Id}", created);
    }

    [HttpPost("admin/mineras/{id:guid}/proyectos")]
    public async Task<ActionResult<ProjectDto>> CreateProject(Guid id, CreateProjectRequest request, CancellationToken ct)
    {
        var created = await admin.CreateProjectAsync(id, request, user.UserId, ct);
        return Created($"/api/v1/proyectos/{created.Id}", created);
    }
}
