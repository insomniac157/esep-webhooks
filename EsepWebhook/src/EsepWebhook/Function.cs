using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Amazon.Lambda.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Use default JSON serializer for Lambda
[assembly: LambdaSerializer(typeof(Amazon.Lambda.Serialization.SystemTextJson.DefaultLambdaJsonSerializer))]

namespace EsepWebhook
{
    public class Function
    {
        private static readonly HttpClient http = new HttpClient();

        // Lambda entry point
        public async Task<string> FunctionHandler(object input, ILambdaContext context)
        {
            context.Logger.LogInformation($"FunctionHandler received: {input}");

            // Parse JSON safely
            var payloadString = input?.ToString() ?? "{}";
            JObject envelope;
            try
            {
                envelope = JObject.Parse(payloadString);
            }
            catch
            {
                envelope = new JObject();
            }

            // If payload came via API Gateway, extract body
            string gitHubJson =
                envelope.TryGetValue("body", out var bodyToken) && bodyToken.Type == JTokenType.String
                    ? (string)bodyToken
                    : payloadString;

            JObject gitHubEvent;
            try
            {
                gitHubEvent = JObject.Parse(gitHubJson);
            }
            catch (Exception ex)
            {
                context.Logger.LogError($"Could not parse GitHub JSON: {ex.Message}");
                return "Invalid payload";
            }

            // Extract issue URL
            var issueUrl = gitHubEvent.SelectToken("issue.html_url")?.ToString();
            if (string.IsNullOrWhiteSpace(issueUrl))
            {
                context.Logger.LogWarning("No issue.html_url found in payload.");
                return "No issue url";
            }

            // Build Slack message
            var slackPayload = new
            {
                text = $"Issue Created: {issueUrl}"
            };
            var content = new StringContent(JsonConvert.SerializeObject(slackPayload), Encoding.UTF8, "application/json");

            // Get Slack URL from environment variable
            var slackUrl = Environment.GetEnvironmentVariable("SLACK_URL");
            if (string.IsNullOrWhiteSpace(slackUrl))
            {
                context.Logger.LogError("SLACK_URL env var is not set.");
                return "Slack URL missing";
            }

            // Post to Slack
            var response = await http.PostAsync(slackUrl, content);
            var responseText = await response.Content.ReadAsStringAsync();

            context.Logger.LogInformation($"Slack response: {response.StatusCode} {responseText}");
            return $"Posted to Slack: {issueUrl}";
        }
    }
}
