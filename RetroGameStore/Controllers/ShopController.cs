using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetroGameStore.Data;
using RetroGameStore.Models;
using Stripe;
using Stripe.Checkout;

namespace RetroGameStore.Controllers;

public class ShopController(ApplicationDbContext db, IConfiguration config, IWebHostEnvironment environment) : Controller
{
    private const string PendingKey = "PendingCheckout";
    private const int MaxQuantity = 99;
    private string? StripeKey => config["Stripe:SecretKey"];
    private bool StripeConfigured => StripeKey?.StartsWith("sk_test_", StringComparison.Ordinal) == true;

    public async Task<IActionResult> Index() => View(await db.Categories.OrderBy(c => c.Name).ToListAsync());

    public async Task<IActionResult> Browse(int? id, string? search)
    {
        var query = db.Products.Include(p => p.Category).AsQueryable();
        if (id.HasValue)
        {
            var category = await db.Categories.FindAsync(id.Value);
            if (category == null) return NotFound();
            ViewBag.CategoryName = category.Name;
            query = query.Where(p => p.CategoryId == id);
        }
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(p => p.Name.Contains(search.Trim()));
        ViewBag.Search = search;
        ViewBag.CategoryId = id;
        return View(await query.OrderBy(p => p.Name).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> AddToCart(int productId, int quantity)
    {
        var product = await db.Products.FindAsync(productId);
        if (product == null) return NotFound();
        if (quantity < 1 || quantity > MaxQuantity)
        {
            TempData["Error"] = "Choose a quantity between 1 and 99.";
            return RedirectToAction(nameof(Browse));
        }

        var key = await CartKeyAsync();
        var item = await db.Carts.FirstOrDefaultAsync(c => c.ProductId == productId && c.CustomerId == key);
        if (item != null)
        {
            if (item.Quantity + quantity > MaxQuantity)
            {
                TempData["Error"] = "A cart line can contain at most 99 copies.";
                return RedirectToAction(nameof(Cart));
            }
            item.Quantity += quantity;
        }
        else
        {
            db.Carts.Add(new Cart
            {
                ProductId = productId, Quantity = quantity, Price = product.Price,
                CustomerId = key, DateCreated = DateTime.Now
            });
        }
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Cart));
    }

    public async Task<IActionResult> Cart()
    {
        var key = await CartKeyAsync();
        var items = await LoadCart(key);
        return View(items);
    }

    [HttpPost]
    public async Task<IActionResult> UpdateCart(int id, int quantity)
    {
        var key = await CartKeyAsync();
        var item = await db.Carts.FirstOrDefaultAsync(c => c.Id == id && c.CustomerId == key);
        if (item == null) return NotFound();
        if (quantity < 1 || quantity > MaxQuantity)
            TempData["Error"] = "Choose a quantity between 1 and 99.";
        else
        {
            item.Quantity = quantity;
            await db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Cart));
    }

    [HttpPost]
    public async Task<IActionResult> RemoveFromCart(int id)
    {
        var key = await CartKeyAsync();
        var item = await db.Carts.FirstOrDefaultAsync(c => c.Id == id && c.CustomerId == key);
        if (item == null) return NotFound();
        db.Carts.Remove(item);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Cart));
    }

    [Authorize]
    public async Task<IActionResult> Checkout()
    {
        var items = await LoadCart(await CartKeyAsync());
        if (items.Count == 0) return EmptyCart();
        ViewBag.Total = Total(items);
        return View(new Order());
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> Checkout([Bind("FirstName,LastName,Address,City,Province,PostalCode,Phone")] Order order)
    {
        var key = await CartKeyAsync();
        var items = await LoadCart(key);
        if (items.Count == 0) return EmptyCart();
        order.CustomerId = User.Identity!.Name!;
        ModelState.Remove(nameof(Order.CustomerId));
        if (!new[] { "AB", "BC", "MB", "NB", "NL", "NS", "NT", "NU", "ON", "PE", "QC", "SK", "YT" }.Contains(order.Province))
            ModelState.AddModelError(nameof(Order.Province), "Choose a valid Canadian province or territory.");
        ViewBag.Total = Total(items);
        if (!ModelState.IsValid) return View(order);

        order.OrderDate = DateTime.Now;
        order.OrderTotal = Total(items);
        var pending = new PendingCheckout(order, key, Snapshot(items), Guid.NewGuid().ToString("N"), null);
        HttpContext.Session.SetObject(PendingKey, pending);
        return RedirectToAction(nameof(Payment));
    }

    [Authorize]
    public IActionResult Payment()
    {
        var pending = GetPending();
        if (pending == null) return RedirectToAction(nameof(Checkout));
        ViewBag.Total = pending.Order.OrderTotal;
        ViewBag.StripeConfigured = StripeConfigured;
        ViewBag.PaymentAvailable = StripeConfigured || environment.IsDevelopment();
        return View();
    }

    [Authorize, HttpPost]
    public async Task<IActionResult> ProcessPayment()
    {
        var pending = GetPending();
        if (pending == null) return RedirectToAction(nameof(Checkout));
        var items = await LoadCart(pending.CartKey);
        if (items.Count == 0 || Snapshot(items) != pending.CartSnapshot)
            return ChangedCart();

        if (!StripeConfigured)
        {
            if (!environment.IsDevelopment())
            {
                TempData["Error"] = "Payment is not configured.";
                return RedirectToAction(nameof(Payment));
            }
            // Local classroom simulation. No card details are collected or charged.
            return await CompleteOrder(pending);
        }

        var service = new SessionService(new StripeClient(StripeKey));
        var origin = $"{Request.Scheme}://{Request.Host}";
        try
        {
            var session = await service.CreateAsync(new SessionCreateOptions
            {
                AllowedPaymentMethodTypes = new List<string> { "card" },
                Mode = "payment",
                ClientReferenceId = pending.Token,
                SuccessUrl = origin + "/Shop/SaveOrder?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = origin + "/Shop/Payment",
                LineItems = items.Select(item => new SessionLineItemOptions
                {
                    Quantity = item.Quantity,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        UnitAmount = Cents(item.Price),
                        Currency = "cad",
                        ProductData = new SessionLineItemPriceDataProductDataOptions { Name = item.Product.Name }
                    }
                }).ToList()
            }, new RequestOptions { IdempotencyKey = pending.Token });
            HttpContext.Session.SetObject(PendingKey, pending with { StripeSessionId = session.Id });
            return Redirect(session.Url);
        }
        catch (StripeException)
        {
            TempData["Error"] = "Stripe test checkout could not be started. Verify your test API key.";
            return RedirectToAction(nameof(Payment));
        }
    }

    // Stripe redirects here only in test mode. The ID, status, currency, amount
    // and pending checkout token are verified server-side before saving.
    [Authorize]
    public async Task<IActionResult> SaveOrder(string? session_id)
    {
        var pending = GetPending();
        if (!StripeConfigured || pending == null || string.IsNullOrEmpty(session_id) ||
            session_id != pending.StripeSessionId)
            return RedirectToAction("Index", "Orders");
        try
        {
            var session = await new SessionService(new StripeClient(StripeKey)).GetAsync(session_id);
            if (session.PaymentStatus != "paid" || session.Currency != "cad" ||
                session.AmountTotal != Cents(pending.Order.OrderTotal) || session.ClientReferenceId != pending.Token)
            {
                TempData["Error"] = "Stripe could not confirm this payment.";
                return RedirectToAction(nameof(Payment));
            }
            return await CompleteOrder(pending);
        }
        catch (StripeException)
        {
            TempData["Error"] = "Payment verification failed. Please retry.";
            return RedirectToAction(nameof(Payment));
        }
    }

    private async Task<IActionResult> CompleteOrder(PendingCheckout pending)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var items = await LoadCart(pending.CartKey);
        if (items.Count == 0 || Snapshot(items) != pending.CartSnapshot)
            return ChangedCart();

        var order = pending.Order;
        order.OrderDate = DateTime.Now;
        order.OrderTotal = Total(items);
        order.OrderDetails = items.Select(item => new OrderDetail
        {
            ProductId = item.ProductId, Quantity = item.Quantity, Price = item.Price
        }).ToList();
        db.Orders.Add(order);
        db.Carts.RemoveRange(items);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        HttpContext.Session.Remove(PendingKey);
        TempData["Success"] = StripeConfigured ? "Test payment confirmed. Order completed." : "Demo purchase completed. No money was charged.";
        return RedirectToAction("Details", "Orders", new { id = order.OrderId });
    }

    private PendingCheckout? GetPending()
    {
        var pending = HttpContext.Session.GetObject<PendingCheckout>(PendingKey);
        return pending?.Order.CustomerId == User.Identity?.Name ? pending : null;
    }

    private async Task<string> CartKeyAsync()
    {
        var guestKey = HttpContext.Session.GetString("CustomerId");
        if (User.Identity?.IsAuthenticated == true)
        {
            var userKey = "user-" + User.FindFirstValue(ClaimTypes.NameIdentifier);
            // Transfer the anonymous cart to the signed-in customer's own cart once.
            if (guestKey != null)
            {
                var guestItems = await db.Carts.Where(c => c.CustomerId == guestKey).ToListAsync();
                var userItems = await db.Carts.Where(c => c.CustomerId == userKey).ToListAsync();
                foreach (var item in guestItems)
                {
                    var existing = userItems.FirstOrDefault(c => c.ProductId == item.ProductId);
                    if (existing == null) item.CustomerId = userKey;
                    else
                    {
                        existing.Quantity = Math.Min(MaxQuantity, existing.Quantity + item.Quantity);
                        db.Carts.Remove(item);
                    }
                }
                await db.SaveChangesAsync();
                HttpContext.Session.Remove("CustomerId");
            }
            return userKey;
        }
        if (guestKey == null)
        {
            guestKey = "guest-" + Guid.NewGuid().ToString("N");
            HttpContext.Session.SetString("CustomerId", guestKey);
        }
        return guestKey;
    }

    private Task<List<Cart>> LoadCart(string key) => db.Carts.Include(c => c.Product)
        .Where(c => c.CustomerId == key).OrderBy(c => c.Id).ToListAsync();
    private static double Total(IEnumerable<Cart> items) => Math.Round(items.Sum(i => i.Quantity * i.Price), 2);
    private static long Cents(double price) => (long)Math.Round(price * 100, MidpointRounding.AwayFromZero);
    private static string Snapshot(IEnumerable<Cart> items) =>
        string.Join("|", items.Select(i => $"{i.Id}:{i.ProductId}:{i.Quantity}:{Cents(i.Price)}"));

    private IActionResult EmptyCart()
    {
        TempData["Error"] = "Add a product before checking out.";
        return RedirectToAction(nameof(Cart));
    }
    private IActionResult ChangedCart()
    {
        HttpContext.Session.Remove(PendingKey);
        TempData["Error"] = "Your cart changed. Please review it and check out again.";
        return RedirectToAction(nameof(Cart));
    }
    public record PendingCheckout(Order Order, string CartKey, string CartSnapshot, string Token, string? StripeSessionId);
}
