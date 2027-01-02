using CustomerManagement.Api.DTOs;
using CustomerManagement.Api.Mappings;
using CustomerManagement.Api.Models;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace CustomerManagement.Api.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class CustomersController : ControllerBase
    {

        private readonly ICustomerService _customerService;

        public CustomersController(ICustomerService customerService)
        {
            _customerService = customerService;
        }

        [HttpGet]
        public async Task<ActionResult<List<CustomerDto>>> GetAllAsync()
        {

            var customers = await _customerService.GetAllAsync();

            var customerDtos = customers
                                .Select(c => CustomerMapper.ToDto(c))
                                .ToList();

            return Ok(customerDtos);

        }


        [HttpGet("{id:int}")]
        [ActionName(nameof(GetByIdAsync))]
        public async Task<ActionResult<CustomerDto>> GetByIdAsync(int id)
        {

            var customer = await _customerService.GetByIdAsync(id);

            if (customer == null)
            {
                return NotFound();
            }

            var customerDto = CustomerMapper.ToDto(customer);
            return Ok(customerDto);

        }


        [HttpGet("inactive")]
        public async Task<ActionResult<List<CustomerDto>>> GetInactiveAsync()
        {

            var customers = await _customerService.GetInactiveAsync();

            var customerDtos = customers
                                .Select(c => CustomerMapper.ToDto(c))
                                .ToList();

            return Ok(customerDtos);

        }


        [HttpGet("search")]
        public async Task<ActionResult<List<CustomerDto>>> Search([FromQuery] string term, CancellationToken cancellationToken, [FromQuery] int take = 50)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return BadRequest("A search term is required.");
            }

            if (take < 1 || take > 100)
            {
                return BadRequest("Take must be between 1 and 100.");
            }

            var customers = await _customerService.SearchActiveByNameAsync(term.Trim(), take, cancellationToken);

            var customerDtos = customers
                                .Select(c => CustomerMapper.ToDto(c))
                                .ToList();

            return Ok(customerDtos);

        }


        [HttpPost]
        public async Task<ActionResult<CustomerDto>> AddAsync([FromBody] CreateCustomerDto dto)
        {
            var customer = CustomerMapper.ToEntity(dto);

            var savedCustomer = await _customerService.AddAsync(customer);

            var customerDto = CustomerMapper.ToDto(savedCustomer);

            return CreatedAtAction(
                nameof(GetByIdAsync),
                new { id = customerDto.Id },
                customerDto);

        }


        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateAsync([FromBody] UpdateCustomerDto dto, int id)
        {

            var customer = await _customerService.GetByIdAsync(id);

            if (customer == null)
                return NotFound();

            CustomerMapper.UpdateEntity(dto, customer);

            await _customerService.UpdateAsync(customer);

            return NoContent();

        }


        [HttpPost("{id:int}/reactivate")]
        public async Task<IActionResult> ReactivateAsync(int id)
        {
            try
            {
                await _customerService.ReactivateAsync(id);

                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }


        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteAsync(int id)
        {
            try
            {
                await _customerService.DeleteAsync(id);

                return NoContent();
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
        }


    }
}
