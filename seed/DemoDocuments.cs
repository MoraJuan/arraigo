using System.Globalization;
using System.Text.Json;

using Arraigo.Domain;
using Arraigo.Domain.Common;
using Arraigo.Domain.Documents;

using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Arraigo.Seed;

public sealed record DemoDocument(DocumentType Type, DocumentData Data, Dictionary<string, double> Confidence, string PdfPath);

/// <summary>
/// Builds the six documents of a supplier: the typed data, a fictitious PDF (QuestPDF) with a "DOCUMENTO FICTICIO – DEMO"
/// watermark, and the sidecar <c>.extraction.json</c> the FakeDocumentExtractor returns for that PDF.
/// </summary>
public sealed class DemoDocuments(string outputDirectory, DateOnly today, Random random, IReadOnlyList<SupplierSpec> allSpecs)
{
    private readonly Dictionary<string, List<PayrollEmployee>> _payrolls = [];

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    private static readonly string[] SanJuanDepartments =
    [
        "Capital", "Rawson", "Rivadavia", "Chimbas", "Santa Lucía", "Pocito", "Albardón", "Iglesia", "Jáchal", "Calingasta",
        "Ullum", "Zonda", "Sarmiento", "25 de Mayo", "Caucete", "9 de Julio", "San Martín", "Angaco", "Valle Fértil",
    ];

    private static readonly (string Province, string Department)[] Elsewhere =
    [
        ("Mendoza", "Las Heras"), ("Mendoza", "Godoy Cruz"), ("Mendoza", "Guaymallén"), ("San Luis", "Capital"), ("Córdoba", "Capital"),
    ];

    private int _cuilSequence = 10_000_000;

    public DateOnly LastClosedPeriod => new DateOnly(today.Year, today.Month, 1).AddMonths(-1);

    public IReadOnlyList<DemoDocument> Build(SupplierSpec spec, Cuit cuit, Cuit otherCuit)
    {
        var dir = Path.Combine(outputDirectory, spec.Slug);
        Directory.CreateDirectory(dir);
        var period = LastClosedPeriod.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        var employees = EmployeesFor(spec);

        var docs = new List<(DocumentType Type, DocumentData Data)>
        {
            (DocumentType.ArcaCertificate, new ArcaCertificateData(cuit.Value, spec.Name, spec.FiscalProvince, spec.FiscalDepartment,
                spec.FiscalDepartment, Activities(spec.Category), spec.Defect switch
                {
                    Defect.ArcaExpired => today.AddDays(-41),
                    Defect.ArcaExpiring => today.AddDays(-21),
                    _ => today.AddDays(-6),
                })),
            (DocumentType.F931, new F931Data(cuit.Value, period,
                spec.Defect == Defect.PayrollMismatch ? spec.Employees + 3 : spec.Employees)),
            (DocumentType.PayrollDeclaration, new PayrollDeclarationData(cuit.Value, period, employees)),
            (DocumentType.ArtCertificate, new ArtCertificateData(cuit.Value, "ART Ficticia Cordillerana", new DateOnly(today.Year, 1, 1),
                spec.Defect switch
                {
                    Defect.ArtExpired => today.AddDays(-4),
                    Defect.ArtExpiring => today.AddDays(9),
                    _ => today.AddDays(200),
                }, spec.Employees + 2)),
            (DocumentType.IibbCertificate, new IibbCertificateData(
                spec.Defect == Defect.CuitMismatch ? otherCuit.Value : cuit.Value, spec.Iibb, spec.IibbSeat, today.AddDays(-120))),
        };

        if (spec.Defect != Defect.NoLicense)
        {
            var province = spec.Defect == Defect.LicenseOutside ? spec.OperationalProvince : spec.OperationalProvince;
            docs.Add((DocumentType.SiteLicense, new SiteLicenseData(cuit.Value, spec.SiteAddress ?? $"Calle {random.Next(1, 30)} N° {random.Next(100, 2999)}",
                spec.OperationalDepartment, spec.OperationalDepartment, province, spec.Site == SiteType.None ? SiteType.Office : spec.Site,
                spec.OperationalDepartment, spec.Defect switch
                {
                    Defect.LicenseExpired => today.AddDays(-12),
                    Defect.LicenseExpiring => today.AddDays(11),
                    _ => today.AddDays(300 + random.Next(0, 200)),
                })));
        }

        return [.. docs.Select(d => Write(dir, spec, d.Type, d.Data))];
    }

    private DemoDocument Write(string dir, SupplierSpec spec, DocumentType type, DocumentData data)
    {
        using var json = JsonDocument.Parse(data.ToJson());
        var confidence = json.RootElement.EnumerateObject()
            .ToDictionary(p => p.Name, _ => Math.Round(0.95 + random.NextDouble() * 0.049, 3));
        if (spec.Defect == Defect.LowConfidence && type == DocumentType.PayrollDeclaration)
        {
            confidence["period"] = 0.58; // handwritten period: the reader is unsure
        }

        var pdfPath = Path.Combine(dir, $"{FileName(type)}.pdf");
        RenderPdf(pdfPath, spec, type, json.RootElement);
        File.WriteAllText(Path.ChangeExtension(pdfPath, ".extraction.json"),
            JsonSerializer.Serialize(new { data = json.RootElement, confidence }, new JsonSerializerOptions { WriteIndented = true }));

        return new DemoDocument(type, data, confidence, pdfPath);
    }

    /// <summary>
    /// Monthly payroll snapshots before the current period. Same people as today; before <see cref="SupplierSpec.LocalSince"/>
    /// part of them still had a domicile outside San Juan, which is how the history of an improving supplier looks.
    /// </summary>
    public IEnumerable<PayrollSnapshot> History(SupplierSpec spec, Guid supplierId, PayrollDeclarationData current, int months,
        DateTimeOffset at)
    {
        var employees = current.Employees ?? [];
        for (var m = months; m >= 1; m--)
        {
            var period = LastClosedPeriod.AddMonths(-m);
            var residents = (int)Math.Round(employees.Count * spec.ResidentPctAt(period) / 100.0, MidpointRounding.AwayFromZero);
            var kept = 0;
            var list = employees.Select(e => Provinces.IsSanJuan(e.Province) && kept++ >= residents
                ? new PayrollEmployee(e.Cuil, "Las Heras", "Mendoza")
                : e).ToList();
            yield return PayrollSnapshot.From(supplierId,
                new PayrollDeclarationData(current.Cuit, period.ToString("yyyy-MM", CultureInfo.InvariantCulture), list), at);
        }
    }

    /// <summary>Payroll of a supplier, generated once so a borrower and its lender share the same CUILs.</summary>
    private List<PayrollEmployee> EmployeesFor(SupplierSpec spec)
    {
        if (_payrolls.TryGetValue(spec.Name, out var cached))
        {
            return cached;
        }

        var list = Employees(spec);
        if (spec.Staff is { } staff)
        {
            var lender = EmployeesFor(allSpecs.Single(s => s.Name == staff.From));
            var borrowed = lender.Where(e => Provinces.IsSanJuan(e.Province) == staff.FromResidents).Take(staff.Count).ToList();
            var replaced = 0;
            for (var i = 0; i < list.Count && replaced < borrowed.Count; i++)
            {
                if (Provinces.IsSanJuan(list[i].Province))
                {
                    list[i] = new PayrollEmployee(borrowed[replaced++].Cuil, spec.OperationalDepartment, "San Juan");
                }
            }
        }

        _payrolls[spec.Name] = list;
        return list;
    }

    private List<PayrollEmployee> Employees(SupplierSpec spec)
    {
        var residents = (int)Math.Round(spec.Employees * spec.ResidentPct / 100.0, MidpointRounding.AwayFromZero);
        var list = new List<PayrollEmployee>();
        for (var i = 0; i < spec.Employees; i++)
        {
            var (province, department) = i < residents
                ? ("San Juan", random.NextDouble() < 0.6 && Provinces.IsSanJuan(spec.OperationalProvince)
                    ? spec.OperationalDepartment
                    : SanJuanDepartments[random.Next(SanJuanDepartments.Length)])
                : Elsewhere[random.Next(Elsewhere.Length)];
            list.Add(new PayrollEmployee(NextCuil(), department, province));
        }

        return list;
    }

    private string NextCuil()
    {
        while (true)
        {
            var body = $"20{_cuilSequence++:D8}";
            if (Cuit.ComputeCheckDigit(body) is { } d)
            {
                return body + d;
            }
        }
    }

    private static string[] Activities(SupplierCategory category) => category switch
    {
        SupplierCategory.Industrial => ["Fabricación de estructuras metálicas", "Reparación de maquinaria de uso minero"],
        SupplierCategory.Commercial => ["Venta al por mayor de insumos industriales"],
        _ => ["Servicios de apoyo a la minería"],
    };

    private static string FileName(DocumentType type) => type switch
    {
        DocumentType.ArcaCertificate => "constancia-arca",
        DocumentType.F931 => "f931",
        DocumentType.PayrollDeclaration => "ddjj-nomina",
        DocumentType.ArtCertificate => "certificado-art",
        DocumentType.IibbCertificate => "constancia-iibb",
        _ => "habilitacion",
    };

    private static void RenderPdf(string path, SupplierSpec spec, DocumentType type, JsonElement data)
    {
        QuestPDF.Fluent.Document.Create(c => c.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(40);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor(Colors.Grey.Darken4));

            page.Foreground().AlignCenter().AlignMiddle().Rotate(-35)
                .Text("DOCUMENTO FICTICIO – DEMO").FontSize(44).Bold().FontColor(Colors.Red.Lighten3);

            page.Header().Column(col =>
            {
                col.Item().Text(Issuer(type)).FontSize(9).FontColor(Colors.Grey.Darken1);
                col.Item().Text(DocumentNames.Of(type).ToUpperInvariant()).FontSize(16).Bold();
                col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten1);
            });

            page.Content().PaddingVertical(16).Column(col =>
            {
                col.Spacing(6);
                foreach (var field in data.EnumerateObject().Where(f => f.Value.ValueKind != JsonValueKind.Array || f.Name == "activities"))
                {
                    col.Item().Row(row =>
                    {
                        row.ConstantItem(170).Text(Label(field.Name)).SemiBold();
                        row.RelativeItem().Text(Render(field.Value));
                    });
                }

                if (data.TryGetProperty("employees", out var employees) && employees.ValueKind == JsonValueKind.Array)
                {
                    col.Item().PaddingTop(10).Text($"Nómina declarada ({employees.GetArrayLength()} personas)").Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols => { cols.ConstantColumn(30); cols.RelativeColumn(); cols.RelativeColumn(); cols.RelativeColumn(); });
                        table.Header(h =>
                        {
                            foreach (var title in new[] { "#", "CUIL", "Departamento", "Provincia" })
                            {
                                h.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten1).Text(title).SemiBold();
                            }
                        });
                        var n = 0;
                        foreach (var e in employees.EnumerateArray())
                        {
                            table.Cell().Text((++n).ToString(Es));
                            table.Cell().Text(e.GetProperty("cuil").GetString());
                            table.Cell().Text(e.GetProperty("department").GetString());
                            table.Cell().Text(e.GetProperty("province").GetString());
                        }
                    });
                }
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span("Documento generado para la demo de Arraigo. No tiene validez legal. ").FontSize(8).FontColor(Colors.Grey.Medium);
                t.Span(spec.Name).FontSize(8).FontColor(Colors.Grey.Medium);
            });
        })).GeneratePdf(path);
    }

    private static string Issuer(DocumentType type) => type switch
    {
        DocumentType.ArcaCertificate => "Agencia de Recaudación (simulada) — Constancia de inscripción",
        DocumentType.F931 => "Formulario 931 — Declaración jurada de aportes (simulada)",
        DocumentType.PayrollDeclaration => "Declaración jurada de nómina y domicilio de residencia",
        DocumentType.ArtCertificate => "ART Ficticia Cordillerana — Certificado de cobertura",
        DocumentType.IibbCertificate => "Dirección de Rentas (simulada) — Ingresos Brutos",
        _ => "Municipio (simulado) — Habilitación de establecimiento",
    };

    private static string Label(string field) => field switch
    {
        "cuit" or "employerCuit" or "insuredCuit" => "CUIT",
        "legalName" => "Razón social",
        "fiscalProvince" => "Provincia (domicilio fiscal)",
        "fiscalDepartment" => "Departamento",
        "fiscalLocality" => "Localidad",
        "activities" => "Actividades",
        "issuedOn" => "Fecha de emisión",
        "period" => "Período",
        "employees" => "Empleados declarados",
        "insurer" => "Aseguradora",
        "validFrom" => "Vigencia desde",
        "validTo" => "Vigencia hasta",
        "coveredWorkers" => "Trabajadores cubiertos",
        "regime" => "Régimen",
        "seatJurisdiction" => "Jurisdicción sede",
        "address" => "Domicilio",
        "locality" => "Localidad",
        "department" => "Departamento",
        "province" => "Provincia",
        "siteType" => "Tipo de establecimiento",
        "municipality" => "Municipio",
        "expiresOnDate" => "Vencimiento",
        _ => field,
    };

    private static string Render(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => string.Join(" · ", value.EnumerateArray().Select(v => v.GetString())),
        JsonValueKind.String => value.GetString() switch
        {
            "SanJuanLocal" => "Contribuyente local — San Juan",
            "MultilateralAgreement" => "Convenio Multilateral",
            "OtherProvince" => "Contribuyente local — otra provincia",
            "Workshop" => "Taller",
            "Warehouse" => "Depósito",
            "Office" => "Oficina",
            var s when s is { Length: 11 } && s.All(char.IsAsciiDigit) => $"{s[..2]}-{s[2..10]}-{s[10]}",
            var s when DateOnly.TryParseExact(s, "yyyy-MM-dd", out var d) => d.ToString("dd/MM/yyyy", Es),
            var s => s ?? "",
        },
        JsonValueKind.Null => "—",
        _ => value.GetRawText(),
    };
}
