using Arraigo.Application.Alerts;
using Arraigo.Application.Dashboard;
using Arraigo.Application.Documents;
using Arraigo.Application.Orders;
using Arraigo.Application.Review;
using Arraigo.Application.Suppliers;

using Microsoft.Extensions.DependencyInjection;

namespace Arraigo.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<DocumentService>();
        services.AddScoped<DocumentProcessor>();
        services.AddScoped<SupplierAssessmentService>();
        services.AddScoped<SupplierService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<PurchaseOrderService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<AlertService>();
        return services;
    }
}
