using BrowserCentricAiAgent;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Services;

var builder = Host.CreateApplicationBuilder(args);

// Load configuration
builder.Configuration.AddJsonFile("config/appsettings.json", optional: true, reloadOnChange: true);

// Register options
builder.Services.Configure<PlaywrightOptions>(
    builder.Configuration.GetSection(PlaywrightOptions.SectionName));

// Register services
builder.Services.AddSingleton<PlaywrightManager>();
builder.Services.AddSingleton<TaskExecutor>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
