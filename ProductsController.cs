using Microsoft.AspNetCore.Mvc;
using ProductCatalogApi.Models;
using ProductCatalogApi.Services;

namespace ProductCatalogApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly ProductService _productService;

    public ProductsController(ProductService productService)
    {
        _productService = productService;
    }

    /// <summary>Lists all products. Optional ?category= filter. Response is cached.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Product>>> GetAll([FromQuery] string? category)
    {
        var result = await _productService.GetAllAsync();
        AddCacheHeader(result.FromCache);

        IEnumerable<Product> products = result.Value;
        if (!string.IsNullOrWhiteSpace(category))
        {
            products = products.Where(p => p.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return Ok(products);
    }

    /// <summary>Gets a single product by id. Response is cached.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<Product>> GetById(int id)
    {
        var result = await _productService.GetByIdAsync(id);
        AddCacheHeader(result.FromCache);

        return result.Value is null
            ? NotFound(new { error = $"Product {id} was not found." })
            : Ok(result.Value);
    }

    /// <summary>Creates a new product.</summary>
    [HttpPost]
    public async Task<ActionResult<Product>> Create([FromBody] ProductRequest request)
    {
        var product = await _productService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    /// <summary>Updates an existing product.</summary>
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProductRequest request)
    {
        var updated = await _productService.UpdateAsync(id, request);
        return updated ? NoContent() : NotFound(new { error = $"Product {id} was not found." });
    }

    /// <summary>Deletes a product (not allowed if it appears in an order).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            var deleted = await _productService.DeleteAsync(id);
            return deleted ? NoContent() : NotFound(new { error = $"Product {id} was not found." });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    // Handy for demos: HIT means the data came from memory, MISS means it came from SQL Server.
    private void AddCacheHeader(bool fromCache) =>
        Response.Headers["X-Cache"] = fromCache ? "HIT" : "MISS";
}
