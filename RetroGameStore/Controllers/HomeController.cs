using Microsoft.AspNetCore.Mvc;
using RetroGameStore.Models;
using System.Diagnostics;
using RetroGameStore.Data;
using Microsoft.EntityFrameworkCore;

namespace RetroGameStore.Controllers
{
    public class HomeController(ApplicationDbContext db) : Controller
    {
        public async Task<IActionResult> Index()
        {
            return View(await db.Categories.OrderBy(c => c.Name).ToListAsync());
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
