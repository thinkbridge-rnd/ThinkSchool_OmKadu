using Microsoft.EntityFrameworkCore;
using QuotesEF.Data;
using QuotesEF.Routes;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddDbContext<QuotesDbContext>(options => //registering DBContext
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default"));
    if (builder.Environment.IsDevelopment())
    //LogTo() ->Sends EF Core logs to a specified destination
    // Console.WriteLine -> Displays logs in the terminal
    // LogLevel.Information  ->  Includes executed SQL commands
    // EnableSensitiveDataLogging() ->   Allows actual parameter values to appear in logs
    {
        options.LogTo(Console.WriteLine, LogLevel.Information);
        options.EnableSensitiveDataLogging();
    }
}
    );

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapTrackingPoints(); //goes to Routes/EFRouting

app.Run();

