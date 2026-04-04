using BrowserCentricAiAgent;
using BrowserCentricAiAgent.Managers;
using BrowserCentricAiAgent.Models;
using BrowserCentricAiAgent.Services;
using BrowserCentricAiAgent.AI;
using BrowserCentricAiAgent.Controllers;
using BrowserCentricAiAgent.Extractors;
using BrowserCentricAiAgent.Notifiers;

var builder = Host.CreateApplicationBuilder(args);

// Load configuration
builder.Configuration.AddJsonFile("config/appsettings.json", optional: true, reloadOnChange: true);

// Register options
builder.Services.Configure<PlaywrightOptions>(
    builder.Configuration.GetSection(PlaywrightOptions.SectionName));
builder.Services.Configure<TelegramOptions>(
    builder.Configuration.GetSection(TelegramOptions.SectionName));
builder.Services.Configure<TaskOptions>(
    builder.Configuration.GetSection(TaskOptions.SectionName));

// Register core services
// PlaywrightManager: singleton — manages single browser lifecycle
builder.Services.AddSingleton<PlaywrightManager>();

// AiBrain: singleton — stateless, only needs logger
builder.Services.AddSingleton<AiBrain>();

// ActionController and AomExtractor: transient — receive IPage per-call, not via DI
builder.Services.AddTransient<ActionController>();
builder.Services.AddTransient<AomExtractor>();

// IHttpClientFactory — required for TelegramNotifier
builder.Services.AddHttpClient();

// TelegramNotifier: singleton — uses IHttpClientFactory
builder.Services.AddSingleton<TelegramNotifier>();

// TaskExecutor: singleton — orchestrates per-task lifecycle
builder.Services.AddSingleton<TaskExecutor>();

// Register background worker
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
