using Logos.AI.Core.ServiceDefaults;
using Microsoft.Extensions.AI;
using Logos.AI.Core.Web.Components;
using Logos.AI.Core.Web.Services;
using Logos.AI.Core.Web.Services.Ingestion;
using Logos.AI.Engine;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();

var aiSection = builder.Configuration.GetSection("Ai");
var openAiKey = aiSection["OpenAI:Key"] ?? aiSection["ApiKey"];
if (!string.IsNullOrWhiteSpace(openAiKey) &&
	string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("openai")))
{
	builder.Configuration["ConnectionStrings:openai"] = $"Key={openAiKey}";
}

var chatModelId = aiSection["OpenAI:Chat:ModelId"] ?? "gpt-4o";
var embeddingModelId = aiSection["OpenAI:Embedding:ModelId"] ?? "text-embedding-3-small";

var openai = builder.AddOpenAIClient("openai");
openai.AddChatClient(chatModelId)
	.UseFunctionInvocation()
	.UseOpenTelemetry(configure: c =>
		c.EnableSensitiveData = builder.Environment.IsDevelopment());
openai.AddEmbeddingGenerator(embeddingModelId);

builder.AddQdrantClient("vectordb");
builder.Services.AddQdrantVectorStore();
builder.Services.AddQdrantCollection<Guid, IngestedChunk>(IngestedChunk.CollectionName);
builder.Services.AddSingleton<DataIngestor>();
builder.Services.AddSingleton<SemanticSearch>();
builder.Services.AddKeyedSingleton("ingestion_directory", new DirectoryInfo(Path.Combine(builder.Environment.WebRootPath, "Data")));
builder.AddLogosEngine();

var app = builder.Build();

app.MapDefaultEndpoints();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
	app.UseExceptionHandler("/Error", createScopeForErrors: true);
	// The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
	app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAntiforgery();

app.UseStaticFiles();
app.MapRazorComponents<App>()
	.AddInteractiveServerRenderMode();

await app.RunAsync();
