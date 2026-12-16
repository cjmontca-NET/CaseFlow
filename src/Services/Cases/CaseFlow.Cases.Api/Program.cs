using System.Text.Json.Serialization;
using CaseFlow.Cases.Api;
using CaseFlow.Cases.Application;
using CaseFlow.Cases.Infrastructure;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddCaseFlowAuthentication();
builder.Services.AddOpenApi();
// Statuses and priorities travel as names over HTTP. The state store keeps its own serializer.
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddControllers().AddDapr(); // enables CloudEvents + Dapr subscriptions
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<TriageOptions>(builder.Configuration.GetSection(TriageOptions.SectionName));
builder.Services.AddScoped<CaseService>();
builder.Services.AddCasesInfrastructure();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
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
