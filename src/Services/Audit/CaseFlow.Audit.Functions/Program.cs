using Azure.Data.Tables;
using CaseFlow.Audit.Functions;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);

builder.ConfigureFunctionsWebApplication();
builder.AddCaseFlowAuthentication();
// The same storage account the Functions host uses (Azurite locally).
builder.Services.AddSingleton(_ =>
    new AuditStore(new TableClient(builder.Configuration["AzureWebJobsStorage"], AuditStore.TableName)));

await builder.Build().RunAsync();
