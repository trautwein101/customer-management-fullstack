using System.ComponentModel.DataAnnotations;

namespace CustomerManagement.Api.Options
{
    /// <summary>
    /// Provider-neutral settings for the AI Customer Assistant, bound from the
    /// "AiAssistant" configuration section (data-model.md, research.md R11).
    /// Provider-specific settings (such as Anthropic's API key and effort) live in their own
    /// options class, so this class never changes when a provider is added.
    /// </summary>
    public class AiAssistantOptions
    {
        /// <summary>The configuration section these settings are read from.</summary>
        public const string SectionName = "AiAssistant";

        /// <summary>
        /// Which IChatClient to build, for example "Anthropic".
        /// No C# default: a missing value must fail at startup (R11).
        /// </summary>
        [Required]
        public string Provider { get; set; } = string.Empty;

        /// <summary>
        /// The provider's model ID, for example "claude-haiku-5-5".
        /// No C# default: the model ID lives only in configuration (Principle VIII).
        /// </summary>
        [Required]
        public string Model { get; set; } = string.Empty;

        /// <summary>Upper limit on tokens the model may generate per reply.</summary>
        [Range(1, 32000)]
        public int MaxOutputTokens { get; set; }

        /// <summary>Maximum model round-trips (tool-calling iterations) per question.</summary>
        [Range(1, 10)]
        public int MaxToolIterations { get; set; }

        /// <summary>Hard timeout for one question, in seconds (FR-024).</summary>
        [Range(1, 300)]
        public int TimeoutSeconds { get; set; }

        /// <summary>Per-user rate limit (FR-023).</summary>
        [Range(1, 1000)]
        public int MaxQuestionsPerMinute { get; set; }

        /// <summary>Maximum customers returned by a name search (FR-010).</summary>
        [Range(1, 100)]
        public int MaxSearchResults { get; set; }
    }
}
