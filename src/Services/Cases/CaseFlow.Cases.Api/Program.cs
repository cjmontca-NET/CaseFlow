using CaseFlow.Cases.Api;
using CaseFlow.Cases.Application;
using CaseFlow.Cases.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddControllers().AddDapr(); // enables CloudEvents + Dapr subscriptions
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<TriageOptions>(builder.Configuration.GetSection(TriageOptions.SectionName));
builder.Services.AddScoped<CaseService>();
builder.Services.AddCasesInfrastructure();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseCloudEvents();
app.MapSubscribeHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapCaseEndpoints();
app.MapDefaultEndpoints();

await app.RunAsync();
