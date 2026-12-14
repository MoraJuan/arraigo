using System.Net;
using System.Net.Http.Json;
using System.Text;

using Arraigo.Application;
using Arraigo.Application.Alerts;
using Arraigo.Application.Dashboard;
using Arraigo.Domain;
using Arraigo.Domain.Documents;
using Arraigo.Infrastructure.Identity;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Arraigo.Api.IntegrationTests;

[Collection(nameof(ApiCollection))]
public sealed class ApiTests(ApiFactory api)
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = ApiFactory.Json;

    [Fact]
    public async Task Health_endpoint_reports_healthy() =>
        (await api.CreateClient().GetStringAsync("/health")).Should().Be("Healthy");

    [Theory]
    [InlineData(Roles.Supplier)]
    [InlineData(Roles.Mining)]
    [InlineData(Roles.Admin)]
    public async Task Each_role_can_log_in_and_gets_its_role_in_the_token(string role)
    {
        var email = $"login-{Guid.NewGuid():N}@test.com";
        await using (var scope = api.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, DisplayName = role };
            await users.CreateAsync(user, ApiFactory.Password);
            await users.AddToRoleAsync(user, role);
        }

        var auth = await ApiFactory.LoginAsync(api.CreateClient(), email, ApiFactory.Password);
        auth.Role.Should().Be(role);
        auth.Token.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Wrong_password_returns_problem_details_in_spanish()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email = "nadie@test.com", password = "x" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Email o contraseña incorrectos");
    }

    [Fact]
    public async Task Register_rejects_invalid_cuit()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/v1/auth/register-proveedor",
            new { email = "x@test.com", password = ApiFactory.Password, cuit = "30-71234567-0", legalName = "X" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Supplier_edits_its_company()
    {
        var (client, _, _) = await api.NewSupplierAsync();

        var response = await client.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Talleres Test SRL",
            fiscalAddress = new { province = "San Juan", department = "Capital", locality = "San Juan" },
            operationalAddress = new { province = "San Juan", department = "Iglesia", locality = "Rodeo" },
            operationalSiteType = "Workshop",
            iibbJurisdiction = "SanJuanLocal",
            category = "Industrial",
            localCapitalPct = 80,
            nationalCapitalPct = 100,
        }, Json);

        response.EnsureSuccessStatusCode();
        var profile = await client.GetFromJsonAsync<SupplierProfileDto>("/api/v1/me/proveedor", Json);
        profile!.LegalName.Should().Be("Talleres Test SRL");
        profile.OperationalAddress!.Department.Should().Be("Iglesia");
    }

    [Fact]
    public async Task Uploading_the_six_documents_ends_validated_and_local_for_both_regimes()
    {
        var (client, _, cuit) = await api.NewSupplierAsync();
        await client.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Local SA",
            operationalSiteType = "Workshop",
            category = "Industrial",
            localCapitalPct = 100,
            nationalCapitalPct = 100,
        }, Json);

        foreach (var (type, data) in api.LocalDocuments(cuit))
        {
            (await ApiFactory.UploadAsync(client, type, api.DemoPdf(data))).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var documents = await client.GetFromJsonAsync<List<DocumentView>>("/api/v1/me/documentos", Json);
        documents.Should().HaveCount(6).And.OnlyContain(d => d.Status == DocumentStatus.Validated);

        var evaluations = await client.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        evaluations.Should().HaveCount(2).And.OnlyContain(e => e.IsLocal);
        evaluations!.Single(e => e.Regime == Regime.SanJuan2827M).Outcomes.Should().HaveCount(5);
    }

    [Fact]
    public async Task Low_resident_share_is_not_local_for_San_Juan_with_a_clear_reason()
    {
        var (client, _, cuit) = await api.NewSupplierAsync();
        await client.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Fachada SA",
            operationalSiteType = "Office",
            category = "Services",
            localCapitalPct = 100,
            nationalCapitalPct = 100,
        }, Json);

        foreach (var (type, data) in api.LocalDocuments(cuit, employees: 25, residents: 16))
        {
            await ApiFactory.UploadAsync(client, type, api.DemoPdf(data));
        }

        var evaluations = await client.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        var sanJuan = evaluations!.Single(e => e.Regime == Regime.SanJuan2827M);
        sanJuan.IsLocal.Should().BeFalse();
        sanJuan.Summary.Should().Contain("64% de empleados residentes en San Juan (mínimo 80%)");
        evaluations!.Single(e => e.Regime == Regime.Rigi).IsLocal.Should().BeTrue();
    }

    [Fact]
    public async Task Document_with_another_cuit_is_flagged_CUIT_NO_COINCIDE()
    {
        var (client, _, cuit) = await api.NewSupplierAsync();
        var other = api.NewCuit();

        foreach (var (type, data) in api.LocalDocuments(cuit))
        {
            var payload = type == DocumentType.IibbCertificate
                ? new IibbCertificateData(other, IibbJurisdiction.SanJuanLocal, "San Juan", ApiFactory.Today.AddDays(-10))
                : data;
            await ApiFactory.UploadAsync(client, type, api.DemoPdf(payload));
        }

        var documents = await client.GetFromJsonAsync<List<DocumentView>>("/api/v1/me/documentos", Json);
        var iibbId = documents!.Single(d => d.Type == DocumentType.IibbCertificate).Id;
        var iibb = (await client.GetFromJsonAsync<DocumentView>($"/api/v1/me/documentos/{iibbId}", Json))!;
        iibb.Status.Should().Be(DocumentStatus.Observed);
        iibb.Findings.Should().Contain(f => f.Code == FindingCodes.CuitMismatch);
    }

    [Fact]
    public async Task Low_confidence_document_goes_to_review_and_admin_correction_is_audited()
    {
        var (client, supplierId, cuit) = await api.NewSupplierAsync();
        var (_, arca) = api.LocalDocuments(cuit).First();
        var confidence = new Dictionary<string, double> { ["cuit"] = 0.99, ["fiscalProvince"] = 0.5, ["issuedOn"] = 0.99 };
        var created = await (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, api.DemoPdf(arca, confidence)))
            .Content.ReadFromJsonAsync<DocumentView>(Json);

        (await client.GetFromJsonAsync<DocumentView>($"/api/v1/me/documentos/{created!.Id}", Json))!.Status
            .Should().Be(DocumentStatus.NeedsReview);

        var admin = await api.UserClientAsync(Roles.Admin);
        (await admin.GetFromJsonAsync<List<DocumentView>>("/api/v1/revision/documentos", Json)).Should().Contain(d => d.Id == created.Id);

        var corrected = (ArcaCertificateData)arca with { FiscalProvince = "San Juan" };
        var review = await admin.PutAsJsonAsync($"/api/v1/revision/documentos/{created.Id}",
            new ReviewRequest(corrected.ToJson(), true, null), Json);
        review.EnsureSuccessStatusCode();
        (await review.Content.ReadFromJsonAsync<DocumentView>(Json))!.Status.Should().Be(DocumentStatus.Validated);

        await api.WithDbAsync(async db =>
            (await db.AuditLog.CountAsync(a => a.EntityId == created.Id && a.Action == "documento.corregir")).Should().Be(1));
    }

    [Fact]
    public async Task Duplicate_file_is_rejected_with_conflict()
    {
        var (client, _, cuit) = await api.NewSupplierAsync();
        var pdf = api.DemoPdf(api.LocalDocuments(cuit).First().Data);

        (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, pdf)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, pdf)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task File_that_is_not_pdf_or_image_is_rejected_even_with_pdf_name()
    {
        var (client, _, _) = await api.NewSupplierAsync();

        var response = await ApiFactory.UploadAsync(client, DocumentType.F931, Encoding.ASCII.GetBytes("MZ fake executable"), "f931.pdf");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Supplier_cannot_read_another_suppliers_document()
    {
        var (owner, _, cuit) = await api.NewSupplierAsync();
        var created = await (await ApiFactory.UploadAsync(owner, DocumentType.ArcaCertificate, api.DemoPdf(api.LocalDocuments(cuit).First().Data)))
            .Content.ReadFromJsonAsync<DocumentView>(Json);
        var (intruder, _, _) = await api.NewSupplierAsync();

        (await intruder.GetAsync($"/api/v1/me/documentos/{created!.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await intruder.GetAsync($"/api/v1/me/documentos/{created.Id}/archivo")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Supplier_cannot_use_mining_endpoints()
    {
        var (client, _, _) = await api.NewSupplierAsync();

        (await client.GetAsync("/api/v1/proveedores")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/v1/revision/documentos")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Mining_company_cannot_edit_documents_or_supplier_data()
    {
        var mining = await api.UserClientAsync(Roles.Mining, await api.NewMiningCompanyAsync());

        (await mining.PutAsJsonAsync($"/api/v1/revision/documentos/{Guid.NewGuid()}", new ReviewRequest("{}", true, null)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mining.PutAsJsonAsync("/api/v1/me/proveedor", new { legalName = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await mining.GetAsync("/api/v1/proveedores")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Mining_company_only_sees_its_own_projects()
    {
        var mine = await api.NewMiningCompanyAsync();
        var other = await api.NewMiningCompanyAsync();
        var foreignProject = new MiningProject(other, "Proyecto ajeno", "Calingasta", false);
        await api.WithDbAsync(async db =>
        {
            db.Projects.Add(foreignProject);
            await db.SaveChangesAsync();
        });
        var mining = await api.UserClientAsync(Roles.Mining, mine);

        (await mining.GetAsync($"/api/v1/proyectos/{foreignProject.Id}/tablero")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Anonymous_requests_are_unauthorized() =>
        (await api.CreateClient().GetAsync("/api/v1/me/proveedor")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Evaluations_are_append_only()
    {
        var (client, supplierId, cuit) = await api.NewSupplierAsync();
        await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, api.DemoPdf(api.LocalDocuments(cuit).First().Data));

        var act = () => api.WithDbAsync(async db =>
        {
            var evaluation = await db.Evaluations.FirstAsync(e => e.SupplierId == supplierId);
            db.Entry(evaluation).Property(e => e.IsLocal).CurrentValue = !evaluation.IsLocal;
            await db.SaveChangesAsync();
        });

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*inmutables*");
    }

    [Fact]
    public async Task Orders_csv_import_reports_invalid_lines()
    {
        var miningId = await api.NewMiningCompanyAsync();
        var project = new MiningProject(miningId, "Proyecto Test", "Iglesia", true);
        await api.WithDbAsync(async db =>
        {
            db.Projects.Add(project);
            await db.SaveChangesAsync();
        });
        var (_, _, cuit) = await api.NewSupplierAsync();
        var mining = await api.UserClientAsync(Roles.Mining, miningId);

        var csv = $"fecha,cuit_proveedor,monto,moneda,tipo,descripcion\n2026-11-02,{cuit},1500000.50,ARS,Bien,Repuestos\n2026-11-03,20-00000000-0,10,ARS,Obra,x\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv), "archivo", "ordenes.csv" } };
        var result = await (await mining.PostAsync($"/api/v1/proyectos/{project.Id}/ordenes/import", form)).Content
            .ReadFromJsonAsync<ImportResultDto>(Json);

        result!.Imported.Should().Be(1);
        result.Errors.Should().ContainSingle().Which.Should().Contain("Línea 3");
    }

    [Fact]
    public async Task Updating_supplier_profile_re_evaluates_existing_documents()
    {
        var (client, _, cuit) = await api.NewSupplierAsync();
        foreach (var (type, data) in api.LocalDocuments(cuit))
        {
            await ApiFactory.UploadAsync(client, type, api.DemoPdf(data));
        }

        var before = await client.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        before!.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal.Should().BeFalse();

        var update = await client.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Local Actualizada SA",
            operationalSiteType = "Workshop",
            category = "Industrial",
            localCapitalPct = 80,
            nationalCapitalPct = 100,
        }, Json);
        update.EnsureSuccessStatusCode();

        var after = await client.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        after!.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal.Should().BeTrue();
    }

    [Fact]
    public async Task Renewed_document_replaces_superseded_expiry_in_supplier_list()
    {
        var (client, supplierId, cuit) = await api.NewSupplierAsync();
        var oldArca = new ArcaCertificateData(cuit, "Renueva SA", "San Juan", "Capital", "San Juan", ["439990"], ApiFactory.Today.AddDays(-25));
        var newArca = oldArca with { IssuedOn = ApiFactory.Today };

        (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, api.DemoPdf(oldArca))).StatusCode.Should().Be(HttpStatusCode.Created);
        (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, api.DemoPdf(newArca))).StatusCode.Should().Be(HttpStatusCode.Created);

        var mining = await api.UserClientAsync(Roles.Mining, await api.NewMiningCompanyAsync());
        var list = await mining.GetFromJsonAsync<PagedResult<SupplierListItemDto>>($"/api/v1/proveedores?q={cuit}", Json);
        list!.Items.Single(s => s.Id == supplierId).NextExpiry.Should().Be(ApiFactory.Today.AddDays(30));
    }

    [Fact]
    public async Task Cookie_auth_authenticates_requests_and_logout_clears_session()
    {
        var cuit = api.NewCuit();
        var client = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var register = await client.PostAsJsonAsync("/api/v1/auth/register-proveedor",
            new { email = $"cookie-{cuit}@test.com", password = ApiFactory.Password, cuit, legalName = "Cookie SRL" });
        register.EnsureSuccessStatusCode();
        register.Headers.TryGetValues("Set-Cookie", out var setCookies).Should().BeTrue();
        setCookies!.Should().Contain(c => c.Contains("arraigo_token=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        // Works without any Authorization header.
        var me = await client.GetFromJsonAsync<SessionInfoDto>("/api/v1/auth/me", Json);
        me!.Role.Should().Be(Roles.Supplier);
        me.Email.Should().Be($"cookie-{cuit}@test.com");

        var logout = await client.PostAsync("/api/v1/auth/logout", null);
        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var afterLogout = await client.GetAsync("/api/v1/auth/me");
        afterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_updates_repromin_via_csv_and_single_endpoint_with_reassessment_and_audit()
    {
        var (supplierClient, supplierId, cuit) = await api.NewSupplierAsync(registeredInRepromin: false);
        await supplierClient.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Repromin Test SA",
            operationalSiteType = "Workshop",
            category = "Industrial",
            localCapitalPct = 100,
            nationalCapitalPct = 100,
        }, Json);
        foreach (var (type, data) in api.LocalDocuments(cuit))
        {
            (await ApiFactory.UploadAsync(supplierClient, type, api.DemoPdf(data))).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        var before = await supplierClient.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        before!.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal.Should().BeFalse();

        var admin = await api.UserClientAsync(Roles.Admin);
        var csv = $"cuit,estado,vencimiento\n{cuit},Inscripto,{ApiFactory.Today.AddYears(1):yyyy-MM-dd}\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv), "archivo", "repromin.csv" } };
        var imported = await (await admin.PostAsync("/api/v1/repromin/import", form)).Content
            .ReadFromJsonAsync<ReprominImportResultDto>(Json);
        imported!.Updated.Should().Be(1);
        imported.Reassessed.Should().Be(1);

        var afterImport = await supplierClient.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        afterImport!.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal.Should().BeTrue();

        var revoke = await admin.PutAsJsonAsync($"/api/v1/proveedores/{supplierId}/repromin",
            new { status = "Expired", validUntil = ApiFactory.Today.AddDays(-1) }, Json);
        revoke.EnsureSuccessStatusCode();

        var afterRevoke = await supplierClient.GetFromJsonAsync<List<EvaluationView>>("/api/v1/me/evaluaciones", Json);
        afterRevoke!.Single(e => e.Regime == Regime.SanJuan2827M).IsLocal.Should().BeFalse();

        var audit = await admin.GetFromJsonAsync<PagedResult<AuditEntryDto>>("/api/v1/auditoria?entidad=Supplier", Json);
        audit!.Items.Should().Contain(a => a.Action == "repromin.actualizar" && a.EntityId == supplierId);
    }

    [Fact]
    public async Task Multi_currency_orders_and_dashboard_exports_and_admin_entities_work_end_to_end()
    {
        var admin = await api.UserClientAsync(Roles.Admin);

        // Create mining company and project via Admin API.
        var companyCuit = api.NewCuit();
        var companyEmail = $"minera-{companyCuit}@test.com";
        var companyRes = await admin.PostAsJsonAsync("/api/v1/admin/mineras", new
        {
            legalName = "Minera Admin Test S.A.",
            cuit = companyCuit,
            adminEmail = companyEmail,
            adminPassword = ApiFactory.Password,
        }, Json);
        companyRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var company = (await companyRes.Content.ReadFromJsonAsync<MiningCompanyDto>(Json))!;

        var projectRes = await admin.PostAsJsonAsync($"/api/v1/admin/mineras/{company.Id}/proyectos", new
        {
            name = "Proyecto MultiMoneda",
            department = "Iglesia",
            rigiAdhered = true,
        }, Json);
        projectRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var project = (await projectRes.Content.ReadFromJsonAsync<ProjectDto>(Json))!;

        // Load USD exchange rate.
        (await admin.PostAsJsonAsync("/api/v1/tipos-cambio", new
        {
            currency = "USD",
            effectiveDate = ApiFactory.Today.AddDays(-30),
            rateToArs = 1000m,
        }, Json)).EnsureSuccessStatusCode();

        // Create one local supplier and one non-local supplier.
        var (localClient, _, localCuit) = await api.NewSupplierAsync();
        await localClient.PutAsJsonAsync("/api/v1/me/proveedor", new
        {
            legalName = "Local USD SA",
            operationalSiteType = "Workshop",
            category = "Industrial",
            localCapitalPct = 100,
            nationalCapitalPct = 100,
        }, Json);
        foreach (var (type, data) in api.LocalDocuments(localCuit))
        {
            await ApiFactory.UploadAsync(localClient, type, api.DemoPdf(data));
        }

        var (_, _, otherCuit) = await api.NewSupplierAsync(registeredInRepromin: false);

        // Log in as the newly created mining company user.
        var mining = api.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await ApiFactory.LoginAsync(mining, companyEmail, ApiFactory.Password);

        var orderDate = ApiFactory.Today.ToString("yyyy-MM-dd");
        var csv = $"fecha,cuit_proveedor,monto,moneda,tipo,descripcion\n{orderDate},{localCuit},500,USD,Bien,Bomba\n{orderDate},{otherCuit},500000,ARS,Bien,Insumos\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv), "archivo", "ordenes.csv" } };
        var imported = await (await mining.PostAsync($"/api/v1/proyectos/{project.Id}/ordenes/import", form)).Content
            .ReadFromJsonAsync<ImportResultDto>(Json);
        imported!.Imported.Should().Be(2);

        var dash = await mining.GetFromJsonAsync<DashboardDto>($"/api/v1/proyectos/{project.Id}/tablero?moneda=ARS", Json);
        dash!.Currency.Should().Be("ARS");
        dash.Data.SanJuan.Denominator.Should().Be(1_000_000m);
        dash.Data.SanJuan.Value.Should().Be(50m);

        var orders = await mining.GetFromJsonAsync<PagedResult<PurchaseOrderDto>>($"/api/v1/proyectos/{project.Id}/ordenes", Json);
        orders!.Items.Single(o => o.Currency == "USD").ConvertedAmount.Should().Be(500_000m);

        var pdf = await mining.GetByteArrayAsync($"/api/v1/proyectos/{project.Id}/tablero/export?formato=pdf&moneda=ARS");
        Encoding.ASCII.GetString(pdf, 0, 5).Should().Be("%PDF-");

        var exportedCsv = await mining.GetStringAsync($"/api/v1/proyectos/{project.Id}/tablero/export?formato=csv&moneda=ARS");
        exportedCsv.Should().Contain("Local USD SA").And.Contain("local_san_juan");
    }

    [Fact]
    public async Task Nightly_alert_check_sends_idempotent_notifications()
    {
        var (client, supplierId, cuit) = await api.NewSupplierAsync();
        // ARCA issued 25 days ago → expires in 5 days (inside the 15-day window).
        var expiringArca = new ArcaCertificateData(cuit, "Vence Pronto SA", "San Juan", "Capital", "San Juan", ["439990"], ApiFactory.Today.AddDays(-25));
        (await ApiFactory.UploadAsync(client, DocumentType.ArcaCertificate, api.DemoPdf(expiringArca))).StatusCode.Should().Be(HttpStatusCode.Created);

        var docId = (await client.GetFromJsonAsync<List<DocumentView>>("/api/v1/me/documentos", Json))!.Single().Id;

        await using (var scope = api.Services.CreateAsyncScope())
        {
            var alerts = scope.ServiceProvider.GetRequiredService<AlertService>();
            await alerts.RunNightlyCheckAsync(CancellationToken.None);
            await alerts.RunNightlyCheckAsync(CancellationToken.None); // second run must be idempotent
        }

        await api.WithDbAsync(async db =>
        {
            var logs = await db.NotificationLogs.Where(n => n.DeduplicationKey.Contains(docId.ToString())).ToListAsync();
            logs.Should().ContainSingle(l => l.DeduplicationKey.StartsWith($"doc-expiry:{docId}:soon:"));
        });
    }
}
