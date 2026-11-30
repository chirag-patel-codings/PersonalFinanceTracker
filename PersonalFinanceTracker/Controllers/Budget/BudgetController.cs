using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PersonalFinanceTracker.Models;
using PersonalFinanceTracker.Services.Contracts;
using PersonalFinanceTracker.Services.Repository;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PersonalFinanceTracker.Controllers
{
    public class BudgetController : Controller
    {

        private readonly IBudgetDetailsRepository _budgetDetailsRepository;
        private readonly IBudgetRepository _budgetRepository;
        private readonly ulong _currentUserId;
        private readonly string _userCurrencyCode, _userCurrencySymbol;
        public BudgetController(IHttpContextAccessor httpContextAccessor, IBudgetDetailsRepository budgetDetailsRepository, IBudgetRepository budgetRepository)
        {

            _budgetDetailsRepository = budgetDetailsRepository;
            _budgetRepository = budgetRepository;
            _currentUserId = ulong.Parse(httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier));
            _userCurrencyCode = httpContextAccessor.HttpContext?.User.FindFirstValue("CurrencyCode");
            _userCurrencySymbol = httpContextAccessor.HttpContext?.User.FindFirstValue("CurrencySymbol");
        
        }


        [Authorize]
        [HttpGet("/budgets")]
        // Index page!!!
        public ActionResult Index(string? connString)
        {

            var budgetDetailsFilter = new BudgetDetailsFilter();
            
            var budgets = _budgetDetailsRepository.GetBudgetDetails(_currentUserId, budgetDetailsFilter.BudgetDetailsStartDate, budgetDetailsFilter.BudgetDetailsEndDate, connString);
            
            return View("Budget", budgets);

        }


        // Returns the records between the BudgetDetailsStartDate and BudgetDetailsEndDate from a 'Post' request...Subsequent after Index page!!
        [Authorize]
        [HttpPost("/budgets")]
        [ValidateAntiForgeryToken]
        public IActionResult Index([FromBody] BudgetDetailsFilter budgetDetailsFilter, string? connString)
        {

            if (ModelState.IsValid)
            {
                var budgetDetails = _budgetDetailsRepository.GetBudgetDetails(_currentUserId, budgetDetailsFilter.BudgetDetailsStartDate, budgetDetailsFilter.BudgetDetailsEndDate, connString);
                var budgetsMonthYear = budgetDetails.Select(b => b.BudgetMonthYear).Distinct();
                var userCurrencyDetails = new { CurrencyCode = _userCurrencyCode, CurrencySymbol = _userCurrencySymbol };

                return Ok(new { budgetDetails, budgetsMonthYear, userCurrencyDetails });
            }
            else
            {
                return BadRequest(new { success = false, message = ModelState.Where(ms => ms.Value.Errors.Count > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Errors.Select(e => e.ErrorMessage).ToList()) });
            }

        }


        // Update or Add New Budget!!!
        // PAGINATION  TO BE  DONE  FROM UI AFTER INSERT/SAVE SUCCESS!!! NOT BY THIS CONTROLLER ACTION!!!
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveBudget([FromBody] BudgetDetails budgetDetails, string? connString = null)
        {

            if (ModelState.IsValid)
            {

                budgetDetails.userId = _currentUserId;

                if (_budgetDetailsRepository.SaveBudgetDetails(budgetDetails, connString))
                {
                    return Ok(new { success = true });
                }
                else
                {
                    return StatusCode(500, new { success = false, message = "Database error occurred." });
                }

            }
            else
            {
                return BadRequest(new { success = false, message = ModelState.Where(ms => ms.Value.Errors.Count > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Errors.Select(e => e.ErrorMessage).ToList()) });
            }

        }


        // Delete the budget detail record
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteBudget([FromBody] BudgetDetails budgetDetails, string? connString = null)
        {

            if (ModelState.IsValid)
            {
                if (_budgetDetailsRepository.DeleteBudgetDetails(_currentUserId, budgetDetails.BudgetId, budgetDetails.BudgetDateDigits, connString))
                {
                    return Ok(new { success = true });
                }
                else
                {
                    return StatusCode(500, new { success = false, message = "Database error occurred." });  // record may not be found!!!
                }
            }
            else
            {
                return BadRequest(new { success = false, message = ModelState.Where(ms => ms.Value.Errors.Count > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Errors.Select(e => e.ErrorMessage).ToList()) });
            }

        }


        // Returns all the budget settings for the current user
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult GetBudgetSettings(string? connString)
        {

            var budgetSettings = _budgetRepository.GetBudgetSettings(_currentUserId, connString);
            return Ok(budgetSettings);

        }


        // Save Budget Settings!!!
        // PAGINATION  TO BE  DONE  FROM UI AFTER INSERT/SAVE SUCCESS!!! NOT BY THIS CONTROLLER ACTION!!!
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SaveBudgetSettings([FromBody] Budget budget, string? connString = null)
        {
            
            if (ModelState.IsValid)
            {

                budget.UserId = _currentUserId;

                if (_budgetRepository.SaveBudgetSettings(budget, connString))
                {
                    return Ok(new { success = true });
                }
                else
                {
                    return StatusCode(500, new { success = false, message = "Database error occurred." });
                }
            }
            else
            {
                return BadRequest(new { success = false, message = ModelState.Where(ms => ms.Value.Errors.Count > 0).ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Errors.Select(e => e.ErrorMessage).ToList()) });
            }

        }

    }

}