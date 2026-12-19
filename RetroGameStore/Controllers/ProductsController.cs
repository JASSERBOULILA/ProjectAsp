using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RetroGameStore.Data;
using RetroGameStore.Models;

namespace RetroGameStore.Controllers;

[Authorize(Roles = "Administrator")]
public class ProductsController(ApplicationDbContext db, IWebHostEnvironment env) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Products.Include(p => p.Category).OrderBy(p => p.Name).ToListAsync());

    [AllowAnonymous]
    public async Task<IActionResult> Details(int? id)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        return product == null ? NotFound() : View(product);
    }

    public IActionResult Create()
    {
        Categories();
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Create([Bind("Name,Price,CategoryId,Description")] Product product, IFormFile? Photo)
    {
        await ValidateProduct(product, Photo);
        if (ModelState.IsValid)
        {
            product.Photo = await SavePhoto(Photo);
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        Categories(product.CategoryId);
        return View(product);
    }

    public async Task<IActionResult> Edit(int? id)
    {
        var product = await db.Products.FindAsync(id);
        if (product == null) return NotFound();
        Categories(product.CategoryId);
        return View(product);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Price,CategoryId,Description")] Product product, IFormFile? Photo)
    {
        if (id != product.Id) return NotFound();
        var existing = await db.Products.FindAsync(id);
        if (existing == null) return NotFound();
        await ValidateProduct(product, Photo);
        if (ModelState.IsValid)
        {
            existing.Name = product.Name;
            existing.Price = product.Price;
            existing.CategoryId = product.CategoryId;
            existing.Description = product.Description;
            existing.Photo = await SavePhoto(Photo) ?? existing.Photo;
            await db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        product.Photo = existing.Photo;
        Categories(product.CategoryId);
        return View(product);
    }

    public async Task<IActionResult> Delete(int? id)
    {
        var product = await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id);
        return product == null ? NotFound() : View(product);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var product = await db.Products.FindAsync(id);
        if (product == null) return NotFound();
        if (await db.OrderDetails.AnyAsync(d => d.ProductId == id))
        {
            TempData["Error"] = "This game cannot be deleted because it appears in an existing order.";
            return RedirectToAction(nameof(Index));
        }
        db.Products.Remove(product);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private void Categories(int? selected = null) =>
        ViewData["CategoryId"] = new SelectList(db.Categories.OrderBy(c => c.Name), "Id", "Name", selected);

    private async Task ValidateProduct(Product product, IFormFile? photo)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == product.CategoryId))
            ModelState.AddModelError(nameof(Product.CategoryId), "Select an existing category.");
        if (!double.IsFinite(product.Price) || Math.Abs(product.Price * 100 - Math.Round(product.Price * 100)) > 0.00001)
            ModelState.AddModelError(nameof(Product.Price), "Enter a valid price with up to two decimal places.");
        if (photo is { Length: > 0 })
        {
            var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
            if (photo.Length > 5 * 1024 * 1024 || !new[] { ".png", ".jpg", ".jpeg", ".webp" }.Contains(extension))
            {
                ModelState.AddModelError("Photo", "Upload a PNG, JPG or WebP image under 5 MB.");
                return;
            }
            await using var stream = photo.OpenReadStream();
            var header = new byte[12];
            var n = await stream.ReadAsync(header);
            var valid = extension switch
            {
                ".png" => n >= 8 && header.Take(8).SequenceEqual(new byte[] {137,80,78,71,13,10,26,10}),
                ".jpg" or ".jpeg" => n >= 3 && header[0] == 255 && header[1] == 216 && header[2] == 255,
                ".webp" => n >= 12 && System.Text.Encoding.ASCII.GetString(header, 0, 4) == "RIFF" &&
                    System.Text.Encoding.ASCII.GetString(header, 8, 4) == "WEBP",
                _ => false
            };
            if (!valid) ModelState.AddModelError("Photo", "The uploaded file is not a recognized image.");
        }
    }

    private async Task<string?> SavePhoto(IFormFile? photo)
    {
        if (photo == null || photo.Length == 0) return null;
        var filename = Guid.NewGuid().ToString("N") + Path.GetExtension(photo.FileName).ToLowerInvariant();
        var directory = Path.Combine(env.WebRootPath, "img", "product-uploads");
        Directory.CreateDirectory(directory);
        await using var stream = System.IO.File.Create(Path.Combine(directory, filename));
        await photo.CopyToAsync(stream);
        return filename;
    }
}
