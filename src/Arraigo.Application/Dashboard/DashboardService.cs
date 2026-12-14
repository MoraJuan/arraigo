using Arraigo.Application.Rules;
using Arraigo.Domain;

using Microsoft.EntityFrameworkCore;

namespace Arraigo.Application.Dashboard;

public sealed record DashboardDto(Guid ProjectId, string ProjectName, string Department, bool RigiAdhered, DateOnly From, DateOnly To,
    DashboardResult Data, IReadOnlyList<string> RuleVersions);

public sealed class DashboardService(IAppDbContext db, IRuleEvaluator rules, TimeProvider clock)
{
    public async Task<IReadOnlyList<ProjectDto>> ListProjectsAsync(Guid miningCompanyId, CancellationToken ct) =>
        await db.Projects.AsNoTracking().Where(p => p.MiningCompanyId == miningCompanyId).OrderBy(p => p.Name)
            .Select(p => new ProjectDto(p.Id, p.Name, p.Department, p.RigiAdhered)).ToListAsync(ct);

    public async Task<DashboardDto> GetAsync(Guid projectId, Guid miningCompanyId, DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var project = await ProjectAsync(db, projectId, miningCompanyId, ct);
        var end = to ?? DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? end.AddMonths(-12).AddDays(1);

        var orders = await db.PurchaseOrders.AsNoTracking()
            .Where(o => o.ProjectId == projectId && o.Date >= start && o.Date <= end)
            .Select(o => new DashboardOrder(o.SupplierId, o.Date, o.Amount, o.Type)).ToListAsync(ct);
        var supplierIds = orders.Select(o => o.SupplierId).Distinct().ToList();

        var suppliers = (await db.Suppliers.AsNoTracking().Where(s => supplierIds.Contains(s.Id)).ToListAsync(ct))
            .Select(s => new DashboardSupplier(s.Id, s.LegalName, s.Category, s.OperationalAddress?.Department, s.OperationalAddress?.Province))
            .ToList();
        var evaluations = await db.Evaluations.AsNoTracking().Where(e => supplierIds.Contains(e.SupplierId))
            .Select(e => new EvaluationPoint(e.SupplierId, e.Regime, e.ReferenceDate, e.EvaluatedAt, e.IsLocal)).ToListAsync(ct);
        var payrolls = await db.PayrollSnapshots.AsNoTracking().Where(p => supplierIds.Contains(p.SupplierId))
            .Select(p => new PayrollPoint(p.SupplierId, p.Period, p.TotalEmployees, p.ResidentsInSanJuan)).ToListAsync(ct);

        var sanJuan = RuleSetSelector.Select(rules.RuleSets, Regime.SanJuan2827M, end);
        var rigi = RuleSetSelector.Select(rules.RuleSets, Regime.Rigi, end);
        var targets = new DashboardTargets(
            sanJuan?.Target(TargetKeys.LocalPurchasesPct) ?? 0,
            rigi?.Target(TargetKeys.LocalGoodsAndWorksPct) ?? 0,
            sanJuan?.Target(TargetKeys.LocalEmploymentPct) ?? 0);

        var result = DashboardCalculator.Calculate(new DashboardInput(project.Department, project.RigiAdhered, orders, suppliers,
            evaluations, payrolls, targets));

        return new DashboardDto(project.Id, project.Name, project.Department, project.RigiAdhered, start, end, result,
            [.. new[] { sanJuan, rigi }.OfType<RuleSetDefinition>().Select(s => $"{s.Regime} v{s.Version}")]);
    }

    internal static async Task<MiningProject> ProjectAsync(IAppDbContext db, Guid projectId, Guid miningCompanyId, CancellationToken ct) =>
        await db.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId && p.MiningCompanyId == miningCompanyId, ct)
            ?? throw new NotFoundException("Proyecto inexistente.");
}
