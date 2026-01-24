var builder = DistributedApplication.CreateBuilder(args);

// You will need to set the connection string to your own value
// You can do this using Visual Studio's "Manage User Secrets" UI, or on the command line:
//   cd this-project-directory
//   dotnet user-secrets set ConnectionStrings:openai "Key=YOUR-API-KEY"
var openai = builder.AddConnectionString("openai");

var vectorDB = builder.AddQdrant("vectordb")
	.WithDataVolume()
	.WithLifetime(ContainerLifetime.Persistent);

var markitdown = builder.AddContainer("markitdown", "mcp/markitdown")
	.WithArgs("--http", "--host", "0.0.0.0", "--port", "3001")
	.WithHttpEndpoint(targetPort: 3001, name: "http");

var webApp = builder.AddProject<Projects.Logos_AI_Core_Web>("aichatweb-app");
webApp.WithReference(openai);
webApp
	.WithReference(vectorDB)
	.WaitFor(vectorDB);
webApp
	.WithEnvironment("MARKITDOWN_MCP_URL", markitdown.GetEndpoint("http"));

builder.AddProject<Projects.Logos>("logos-api");

await builder.Build().RunAsync();
