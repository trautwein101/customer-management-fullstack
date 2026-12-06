using CustomerManagement.Api.Assistant;
using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Extensions;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CustomerManagement.Api.Controllers
{
    /// <summary>
    /// AI Customer Assistant endpoint (contracts/assistant-api.md). Thin by design: validation is
    /// done by [ApiController] (400 ValidationProblemDetails), the work by IAssistantService.
    /// </summary>
    [ApiController]
    [Route("api/assistant")]
    [Authorize(Roles = "Admin")]
    [EnableRateLimiting(AiAssistantExtensions.RateLimitPolicy)]
    public class AssistantController : ControllerBase
    {
        private readonly IAssistantService _assistantService;

        public AssistantController(IAssistantService assistantService)
        {
            _assistantService = assistantService;
        }

        // POST: api/assistant/ask
        [HttpPost("ask")]
        public async Task<ActionResult<AskAssistantResponseDto>> Ask(
            AskAssistantRequestDto request,
            CancellationToken cancellationToken)
        {
            // The request's token is forwarded: if the client disconnects, the AI call is aborted.
            var userName = User.Identity?.Name ?? "unknown";
            var result = await _assistantService.AskAsync(request.Question, userName, cancellationToken);

            if (result.Outcome == AssistantOutcome.Unavailable)
            {
                // Provider error or timeout: friendly 503 ProblemDetails, no internal details (FR-022, FR-024)
                return Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Assistant temporarily unavailable",
                    detail: "The assistant is temporarily unavailable. Please try again later.");
            }

            return Ok(new AskAssistantResponseDto
            {
                Answer = result.Answer,
                Outcome = result.Outcome.ToString()
            });
        }
    }
}
