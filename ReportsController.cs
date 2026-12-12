using Microsoft.AspNetCore.Mvc;
using ProductCatalogApi.Models;
using ProductCatalogApi.Services;

namespace ProductCatalogApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly ProductService _productService;

    public ReportsController(ProductService productService)
    {
        _productService = productService;
    }

    /// <summary>
    /// Inventory summary per category plus low-stock items.
    /// Built from a DataSet (disconnected model) and cached.
    /// </summary>
    /// <param name="threshold">Products with stock at or below this number are listed as low stock.</param>
    [HttpGet("inventory")]
    public ActionResult<InventoryReport> GetInventory([FromQuery] int threshold = 10)
    {
        if (threshold < 0)
        {
            return BadRequest(new { error = "threshold cannot be negative." });
        }

        var result = _productService.GetInventoryReport(threshold);
        Response.Headers["X-Cache"] = result.FromCache ? "HIT" : "MISS";
        return Ok(result.Value);
    }
}
