using System.ComponentModel.DataAnnotations;

namespace CustomerManagement.Api.Options
{
    /// <summary>
    /// Anthropic-specific settings, bound from the "Anthropic" configuration section
    /// (data-model.md, research.md R11). Only the Anthropic branch of AddAiAssistant() reads
    /// this class; the rest of the application depends on AiAssistantOptions and IChatClient.
    /// </summary>
    public class AnthropicOptions
    {
        /// <summary>The configuration section these settings are read from.</summary>
        public const string SectionName = "Anthropic";

        /// <summary>
        /// SECRET. Optional: when null, the Anthropic client falls back to the
        /// ANTHROPIC_API_KEY environment variable or an `ant auth login` profile.
        /// Supply it only through User Secrets or an environment variable
        /// (Anthropic__ApiKey), never in appsettings.json, never in code, never in logs.
        /// </summary>
        public string? ApiKey { get; set; }

        /// <summary>
        /// How much reasoning effort Haiku 5.5 spends before answering (research.md R2).
        /// No C# default: it must be supplied by configuration ("low" in appsettings.json).
        /// </summary>
        [Required]
        [AllowedValues("low", "medium", "high")]
        public string Effort { get; set; } = string.Empty;

        /// <summary>
        /// Never expose the key if this object is ever written to a log or debugger output.
        /// </summary>
        public override string ToString() =>
            $"AnthropicOptions {{ ApiKey = {(string.IsNullOrEmpty(ApiKey) ? "(not set)" : "***")}, Effort = {Effort} }}";
    }
}
