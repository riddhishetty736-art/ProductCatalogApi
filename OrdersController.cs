using Microsoft.AspNetCore.Mvc;
using ProductCatalogApi.Data;
using ProductCatalogApi.Models;
using ProductCatalogApi.Services;

namespace ProductCatalogApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderRepository _orderRepository;
    private readonly ProductService _productService;

    public OrdersController(IOrderRepository orderRepository, ProductService productService)
    {
        _orderRepository = orderRepository;
        _productService = productService;
    }

    /// <summary>
    /// Places an order. Stock, order and order items are saved in one transaction.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<Order>> PlaceOrder([FromBody] PlaceOrderRequest request)
    {
        try
        {
            var order = await _orderRepository.PlaceOrderAsync(request);

            // Stock has changed, so cached product data is out of date.
            _productService.InvalidateCache();

            return CreatedAtAction(nameof(GetById), new { id = order.Id }, order);
        }
        catch (OrderException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Gets an order with its line items.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Order>> GetById(int id)
    {
        var order = await _orderRepository.GetByIdAsync(id);
        return order is null
            ? NotFound(new { error = $"Order {id} was not found." })
            : Ok(order);
    }
}
