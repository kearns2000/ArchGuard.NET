using Microsoft.EntityFrameworkCore;

namespace MyApp.Domain
{
    public class Order
    {
        public MyApp.Infrastructure.SqlOrderRepository? Repository { get; set; }
    }
}

namespace MyApp.Infrastructure
{
    public class SqlOrderRepository;
}

namespace MyApp.Api
{
    public class OrdersController
    {
        public AppDbContext? Context { get; set; }
    }
}

namespace MyApp.Api
{
    public class AppDbContext : DbContext;
}

namespace MyApp.Modules.Claims.Features
{
    public class GetClaimHandler
    {
        public MyApp.Modules.Submissions.Infrastructure.SubmissionDbContext? Db { get; set; }
        public MyApp.Modules.Billing.Domain.Invoice? Invoice { get; set; }
    }
}

namespace MyApp.Modules.Claims.Contracts
{
    public class ClaimDto;
}

namespace MyApp.Modules.Submissions.Features
{
    public class CreateSubmissionHandler
    {
        public MyApp.Modules.Claims.Contracts.ClaimDto? Claim { get; set; }
        public MyApp.Modules.Claims.Client.ClaimsClient? Client { get; set; }
    }
}

namespace MyApp.Modules.Claims.Client
{
    public class ClaimsClient;
}

namespace MyApp.Modules.Submissions.Infrastructure
{
    public class SubmissionDbContext;
}

namespace MyApp.Modules.Billing.Domain
{
    public class Invoice;
}

namespace MyApp.ModulesExtended.Features
{
    public class ExtendedHandler
    {
        public MyApp.Infrastructure.SqlOrderRepository? Repository { get; set; }
    }
}

namespace MyApp.Application.Services
{
    public class OrderQueryService
    {
        public MyApp.Domain.Order? Order { get; set; }
    }
}

namespace MyApp.Features.CreateOrder
{
    public class CreateOrderHandler
    {
        public MyApp.Features.CancelOrder.CancelOrderRequest? Request { get; set; }
        public MyApp.Shared.SharedService? Shared { get; set; }
    }
}

namespace MyApp.Features.CancelOrder
{
    public class CancelOrderRequest;
}

namespace MyApp.Shared
{
    public class SharedService;
}

namespace MyApp.Application
{
    public class OrderService
    {
        public MyApp.Domain.Order? Order { get; set; }
    }
}

namespace MyApp.Domain
{
    public class Customer
    {
        public MyApp.Infrastructure.CustomerRepository? Repository { get; set; }
    }
}

namespace MyApp.Infrastructure
{
    public class CustomerRepository;
}

namespace MyApp.Infrastructure
{
    public sealed class InfraMarkerAttribute : Attribute;
}

namespace MyApp.Domain
{
    [MyApp.Infrastructure.InfraMarker]
    public class MarkedOrder;
}
