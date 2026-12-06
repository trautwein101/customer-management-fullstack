using CustomerManagement.Api.Assistant;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T035: the grounding safety net (research.md R6, FR-025). An ID mentioned in an answer must
    /// have been retrieved OR queried by a tool in the same request.
    /// </summary>
    public class GroundingCheckerTests
    {
        [Fact]
        public void AnswerWithOnlyRetrievedIds_IsGrounded()
        {
            var context = new AssistantToolContext();
            context.RecordRetrievedCustomers([5, 8]);

            Assert.True(GroundingChecker.IsGrounded(
                "I found 2 active customer(s) matching 'smi': Ana Smith (ID 5), Bo Smithers (ID 8)", context));
        }

        [Theory]
        [InlineData("Customer 42 is Alex Example.")]
        [InlineData("The record is ID 42.")]
        [InlineData("See #42 for details.")]
        [InlineData("Customer ID 42 was added last week.")]
        public void AnswerWithUnknownId_IsNotGrounded(string answer)
        {
            var context = new AssistantToolContext();
            context.RecordRetrievedCustomer(5);

            Assert.False(GroundingChecker.IsGrounded(answer, context));
        }

        [Fact]
        public void NotFoundAnswer_ForQueriedId_IsGrounded()
        {
            var context = new AssistantToolContext();
            context.RecordQueriedCustomer(999);

            Assert.True(GroundingChecker.IsGrounded("No active customer with ID 999 was found.", context));
        }

        [Theory]
        [InlineData("There are 12 active customers.")]
        [InlineData("I can only look up customer information.")]
        [InlineData("")]
        public void AnswerWithoutIds_IsGrounded(string answer)
        {
            Assert.True(GroundingChecker.IsGrounded(answer, new AssistantToolContext()));
        }
    }
}
