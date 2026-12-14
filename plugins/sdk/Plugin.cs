using System.Text.Json;
using System.Text.Json.Nodes;

namespace QuickStarts.Sdk;

/// <summary>
/// The plugin side of docs/plugins.md: reads JSON-RPC requests from standard input and writes one reply per line.
/// Add this file to a .NET plugin, or implement the same few lines in any language.
/// </summary>
public static class Plugin
{
    /// <param name="handle">Answers <c>panel.get</c> and <c>panel.action</c>; throw to report an error to the user.</param>
    public static void Run(Func<string, JsonObject, JsonObject> handle)
    {
        Console.InputEncoding = Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        while (Console.ReadLine() is { } line)
        {
            var reply = new JsonObject { ["jsonrpc"] = "2.0" };
            try
            {
                var request = JsonNode.Parse(line)!.AsObject();
                reply["id"] = request["id"]?.DeepClone();
                var method = request["method"]!.GetValue<string>();
                reply["result"] = method == "initialize"
                    ? new JsonObject { ["apiVersion"] = 1 }
                    : handle(method, request["params"] as JsonObject ?? []);
            }
            catch (Exception e)
            {
                reply["error"] = new JsonObject { ["code"] = -32000, ["message"] = e.Message };
            }
            Console.WriteLine(reply.ToJsonString());
        }
    }
}
