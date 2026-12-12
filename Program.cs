using WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IInventoryIssues;
using WMS.SLAP.Algorithm.Domain.InterfaceRepositories.IMaterial;
using WMS.SLAP.Algorithm.Infrastructure.Repository.InventoryIssues;
using WMS.SLAP.Algorithm.Algorithm.Core;
using WMS.SLAP.Algorithm.Application.ErrorNotifications;

namespace WMS.SLAP.Algorithm
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            // Add the connection EmployeeType to the container
            // Supplied by user secrets in development and by the ConnectionStrings__DefaultConnection variable in production
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
            }

            // Add the DbContext to the container with the connection EmployeeType
            builder.Services.AddDbContext<SLAPDbContext>(options =>
                options.UseNpgsql(connectionString, b => b.MigrationsAssembly("WMS.SLAP.Algorithm")));


            // Register the AutoMapper services with the assembly
            builder.Services.AddAutoMapper(typeof(ModelToViewModelProfile).Assembly);
            builder.Services.AddMediatR(config => config.RegisterServicesFromAssemblies(AppDomain.CurrentDomain.GetAssemblies()));

            // Solver tuning (time budget, iterations, population sizes): section "SlapAlgorithm" of appsettings.json
            builder.Services.Configure<AlgorithmOptions>(builder.Configuration.GetSection(AlgorithmOptions.SectionName));

            // Map exceptions to JSON error responses (400 invalid input, 404 not found, 500 unexpected)
            builder.Services.AddExceptionHandler<ApiExceptionHandler>();
            builder.Services.AddProblemDetails();

            builder.Services.AddScoped<IReceiptSchedulingRepository, ReceiptSchedulingRepository>();
            builder.Services.AddScoped<IIssueSchedulingRepository, IssueSchedulingRepository>();
            builder.Services.AddScoped<ILocationRepository, LocationRepository>();
            builder.Services.AddScoped<IWarehouseRepository, WarehouseRepository>();
            builder.Services.AddScoped<IReceiptLotRepository, ReceiptLotRepository>();
            builder.Services.AddScoped<IIssueLotRepository, IssueLotRepository>();
            builder.Services.AddScoped<IMaterialRepository, MaterialRepository>();
            builder.Services.AddScoped<IMaterialPropertyRepository, MaterialPropertyRepository>();

            builder.Services.AddControllers();
            // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAll", policy =>
                {
                    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
                });
            });

            var app = builder.Build();

            app.UseExceptionHandler();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseCors("AllowAll");


            app.UseHttpsRedirection();

            app.UseAuthorization();


            app.MapControllers();

            app.Run();
        }
    }

}
