using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using StockTrack.Api.Data;
using StockTrack.Api.Errors;
using StockTrack.Api.Movements;
using StockTrack.Api.Products;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<StockDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("StockTrack")));
builder.Services.AddScoped<StockService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddOpenApi();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnreadableRequestHandler>();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));

    // Someone who sends "quantity" to PUT /products/{id} should be told no, not ignored.
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapProductEndpoints();
app.MapMovementEndpoints();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "StockTrack"));
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<StockDbContext>();
    await db.Database.MigrateAsync();

    if (app.Configuration.GetValue<bool>("SampleData"))
    {
        await SampleData.AddIfEmptyAsync(db, scope.ServiceProvider.GetRequiredService<StockService>());
    }
}

app.Run();
