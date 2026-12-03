using Microsoft.AspNetCore.Mvc;

namespace ehb_connect.Server.Controllers
{
    public class ProjectController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
