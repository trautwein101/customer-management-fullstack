using System.ComponentModel.DataAnnotations;
using CustomerManagement.Api.DTOs;

namespace CustomerManagement.Api.Tests
{
    /// <summary>
    /// T036: data-model.md AskAssistantRequestDto.Question (FR-004). These are the same
    /// DataAnnotations rules [ApiController] applies before the action runs (400 response).
    /// </summary>
    public class AskAssistantRequestDtoTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\t\n")]
        public void EmptyOrWhitespaceQuestion_IsInvalid(string question)
        {
            Assert.NotEmpty(Validate(question));
        }

        [Fact]
        public void QuestionOf501Characters_IsInvalid()
        {
            Assert.NotEmpty(Validate(new string('a', 501)));
        }

        [Fact]
        public void QuestionOf500Characters_IsValid()
        {
            Assert.Empty(Validate(new string('a', 500)));
        }

        [Fact]
        public void NormalQuestion_IsValid()
        {
            Assert.Empty(Validate("How many active customers do we have?"));
        }

        private static List<ValidationResult> Validate(string question)
        {
            var dto = new AskAssistantRequestDto { Question = question };
            var results = new List<ValidationResult>();
            Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
            return results;
        }
    }
}
