using DataPdAI.Gateway.Models;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DataPdAI.Gateway.Services;

public sealed class SwaggerSchemaFilter : ISchemaFilter
{
    public void Apply(
        IOpenApiSchema schema,
        SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema concreteSchema ||
            concreteSchema.Properties is null)
        {
            return;
        }

        if (context.Type == typeof(OpenAIChatRequest))
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "model",
                "messages",
                "max_tokens",
                "temperature",
                "stream",
                "web_search"
            };

            foreach (var property in concreteSchema.Properties.Keys.ToList())
            {
                if (!allowed.Contains(property))
                {
                    concreteSchema.Properties.Remove(property);
                }
            }

            concreteSchema.AdditionalProperties = null;
        }

        if (context.Type == typeof(OpenAIChatMessage))
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "role",
                "content"
            };

            foreach (var property in concreteSchema.Properties.Keys.ToList())
            {
                if (!allowed.Contains(property))
                {
                    concreteSchema.Properties.Remove(property);
                }
            }

            concreteSchema.AdditionalProperties = null;
        }
    }
}
