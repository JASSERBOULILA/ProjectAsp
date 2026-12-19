using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetroGameStore.Data;

namespace RetroGameStore.Controllers;

[Authorize]
public class OrdersController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var orders = db.Orders.AsNoTracking().AsQueryable();
        if (!User.IsInRole("Administrator"))
            orders = orders.Where(o => o.CustomerId == User.Identity!.Name);
        return View(await orders.OrderByDescending(o => o.OrderId).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var order = await db.Orders.AsNoTracking().Include(o => o.OrderDetails)!
            .ThenInclude(d => d.Product).FirstOrDefaultAsync(o => o.OrderId == id);
        if (order == null) return NotFound();
        if (!User.IsInRole("Administrator") && User.Identity?.Name != order.CustomerId)
            return Forbid();
        return View(order);
    }
}
