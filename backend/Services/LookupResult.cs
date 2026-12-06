namespace CustomerManagement.Api.Services
{
    /// <summary>
    /// A lookup's value, or a user-facing validation error. Invalid input is returned, not thrown,
    /// so the AI tool can hand the message back to the model (contracts/assistant-tools.md).
    /// </summary>
    public sealed record LookupResult<T>(T? Value, string? Error)
    {
        public static LookupResult<T> Ok(T? value) => new(value, null);

        public static LookupResult<T> Fail(string error) => new(default, error);
    }
}
