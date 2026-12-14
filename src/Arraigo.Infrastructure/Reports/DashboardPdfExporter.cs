using System.Globalization;

using Arraigo.Application;
using Arraigo.Application.Dashboard;

using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Arraigo.Infrastructure.Reports;

/// <summary>Generates a clean executive PDF snapshot of a project's dashboard KPIs and breakdowns.</summary>
public sealed class DashboardPdfExporter : IDashboardPdfExporter
{
    private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

    static DashboardPdfExporter()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Render(DashboardDto dashboard) =>
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#1C1A17"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("ARRAIGO · REPORTE DE IMPACTO LOCAL").FontSize(8).Bold().FontColor("#7A746B");
                            c.Item().PaddingTop(2).Text(dashboard.ProjectName).FontSize(17).Bold();
                            c.Item().PaddingTop(2).Text(
                                $"Departamento {dashboard.Department} · {(dashboard.RigiAdhered ? "Adherido al RIGI" : "Sin RIGI")} · Período {dashboard.From:dd/MM/yyyy} – {dashboard.To:dd/MM/yyyy}")
                                .FontSize(8.5f).FontColor("#7A746B");
                        });
                        row.ConstantItem(150).AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text($"Moneda base: {dashboard.Currency}").FontSize(8.5f).SemiBold();
                            if (dashboard.UsdToArsRate is { } rate)
                            {
                                c.Item().AlignRight().Text($"TC USD/ARS: {rate.ToString("N2", EsAr)}")
                                    .FontSize(8).FontColor("#7A746B");
                            }
                        });
                    });
                    col.Item().PaddingTop(10).LineHorizontal(1).LineColor("#E7E3DB");
                });

                page.Content().PaddingTop(14).Column(col =>
                {
                    col.Spacing(14);

                    // KPIs
                    col.Item().Row(row =>
                    {
                        row.Spacing(10);
                        row.RelativeItem().Element(c => IndicatorBox(c, "Compras San Juan", dashboard.Data.SanJuan, dashboard.Currency));
                        if (dashboard.Data.Rigi is { } rigi)
                        {
                            row.RelativeItem().Element(c => IndicatorBox(c, "RIGI · Bienes y obras", rigi, dashboard.Currency));
                        }

                        row.RelativeItem().Element(c => IndicatorBox(c, "Empleo local", dashboard.Data.Employment, "personas"));
                    });

                    // Top non-local suppliers
                    if (dashboard.Data.TopNonLocal.Count > 0)
                    {
                        col.Item().Column(section =>
                        {
                            section.Spacing(6);
                            section.Item().Text("Proveedores no locales de mayor impacto").FontSize(11).SemiBold();
                            section.Item().Table(t =>
                            {
                                t.ColumnsDefinition(c =>
                                {
                                    c.RelativeColumn(3);
                                    c.ConstantColumn(55);
                                    c.ConstantColumn(95);
                                    c.ConstantColumn(65);
                                });
                                t.Header(h =>
                                {
                                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(4).Text("Proveedor").Bold();
                                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(4).Text("RIGI").Bold();
                                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(4).AlignRight().Text($"Monto ({dashboard.Currency})").Bold();
                                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(4).AlignRight().Text("Impacto").Bold();
                                });
                                foreach (var item in dashboard.Data.TopNonLocal)
                                {
                                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(4).Text(item.Name);
                                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(4).Text(item.IsLocalRigi ? "Local" : "No local");
                                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(4).AlignRight().Text(FormatMoney(item.Amount, dashboard.Currency));
                                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(4).AlignRight().Text($"-{item.SharePct.ToString("N1", EsAr)}%").FontColor("#DC2626");
                                }
                            });
                        });
                    }

                    // Breakdowns side by side
                    col.Item().Row(row =>
                    {
                        row.Spacing(14);
                        row.RelativeItem().Element(c => BreakdownTable(c, "Por categoría", dashboard.Data.ByCategory, dashboard.Currency));
                        row.RelativeItem().Element(c => BreakdownTable(c, "Por departamento", dashboard.Data.ByDepartment, dashboard.Currency));
                    });

                    // Rule versions
                    if (dashboard.RuleVersions.Count > 0)
                    {
                        col.Item().PaddingTop(4).Text($"Reglas aplicadas: {string.Join(" · ", dashboard.RuleVersions)}")
                            .FontSize(8).FontColor("#7A746B");
                    }
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Arraigo · Reporte generado automáticamente · Página ").FontSize(8).FontColor("#7A746B");
                    x.CurrentPageNumber().FontSize(8).FontColor("#7A746B");
                    x.Span(" de ").FontSize(8).FontColor("#7A746B");
                    x.TotalPages().FontSize(8).FontColor("#7A746B");
                });
            });
        }).GeneratePdf();

    private static void IndicatorBox(IContainer container, string title, IndicatorDto indicator, string unit)
    {
        var accent = indicator.MeetsTarget ? "#15803D" : "#DC2626";
        container.Border(1).BorderColor("#E7E3DB").Padding(10).Column(col =>
        {
            col.Spacing(4);
            col.Item().Text(title).FontSize(9).SemiBold();
            col.Item().Text(indicator.Value.HasValue ? $"{indicator.Value.Value.ToString("N1", EsAr)}%" : "—")
                .FontSize(18).Bold().FontColor(accent);
            col.Item().Text($"Meta {indicator.Target.ToString("N0", EsAr)}% · {(indicator.MeetsTarget ? "Cumple" : "Por debajo")}")
                .FontSize(8).FontColor("#7A746B");
            var detail = unit == "personas"
                ? $"{indicator.Numerator.ToString("N0", EsAr)} de {indicator.Denominator.ToString("N0", EsAr)} empleados"
                : $"{FormatMoney(indicator.Numerator, unit)} de {FormatMoney(indicator.Denominator, unit)}";
            col.Item().Text(detail).FontSize(8).FontColor("#7A746B");
        });
    }

    private static void BreakdownTable(IContainer container, string title, IReadOnlyList<BreakdownDto> rows, string currency)
    {
        container.Column(col =>
        {
            col.Spacing(6);
            col.Item().Text(title).FontSize(11).SemiBold();
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(2);
                    c.ConstantColumn(80);
                    c.ConstantColumn(45);
                });
                t.Header(h =>
                {
                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(3).Text("Grupo").Bold();
                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(3).AlignRight().Text(currency).Bold();
                    h.Cell().BorderBottom(1).BorderColor("#E7E3DB").PaddingVertical(3).AlignRight().Text("% SJ").Bold();
                });
                foreach (var row in rows)
                {
                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(3).Text(row.Label);
                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(3).AlignRight().Text(FormatMoney(row.Amount, currency));
                    t.Cell().BorderBottom(0.5f).BorderColor("#EFECE6").PaddingVertical(3).AlignRight()
                        .Text(row.LocalPct.HasValue ? $"{row.LocalPct.Value.ToString("N1", EsAr)}%" : "—");
                }
            });
        });
    }

    private static string FormatMoney(decimal amount, string currency) =>
        currency == "USD"
            ? $"USD {amount.ToString("N0", EsAr)}"
            : $"$ {amount.ToString("N0", EsAr)}";
}
