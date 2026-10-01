
namespace GrassrootsFootball.API;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddHealthChecks();

        var app = builder.Build();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.MapGet("/", () => Results.Ok(new
        {
            service = "GrassrootsFootball API",
            status = "running",
            environment = app.Environment.EnvironmentName
        })).WithName("GetRoot").WithOpenApi();

        app.MapGet("/health", () => Results.Ok("Healthy")).WithName("GetHealth").WithOpenApi();

        app.Run();
    }
}
