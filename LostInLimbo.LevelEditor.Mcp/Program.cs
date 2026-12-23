using System;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// MCP server over stdio. Stdout carries the protocol, so every log line goes to stderr.
HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.AddSingleton(_ => new EditorInspectClient(EditorInspectClient.ResolveBaseAddress(
  Environment.GetEnvironmentVariable(EditorInspectClient.BaseAddressVariable))));
builder.Services
  .AddMcpServer(options => options.ServerInstructions = ServerGuide.Text)
  .WithStdioServerTransport()
  .WithToolsFromAssembly()
  .WithRequestFilters(filters => filters.AddCallToolFilter(ToolArgumentCheck.Filter));

await builder.Build().RunAsync();
