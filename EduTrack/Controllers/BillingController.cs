using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using EduTrack.Data;
using EduTrack.Models;

namespace EduTrack.Controllers
{
    public class BillingController : Controller
    {
        private readonly ApplicationDbContext _context;

        public BillingController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool IsAuthorized()
        {
            var role = HttpContext.Session.GetString("Role");
            return role == "Admin" || role == "Principal" || role == "Cashier" || role == "Accounting";
        }

        // ==================== DASHBOARD ====================

        // GET: Billing/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            // Get ALL payments with their related billing and student info
            var allPayments = await _context.Payments
                .Include(p => p.Billing)
                    .ThenInclude(b => b.Student)
                .ToListAsync();
            var totalRevenue = allPayments.Sum(p => p.AmountPaid);

            // Get today's revenue
            var todayRevenue = allPayments
                .Where(p => p.PaymentDate.Date == DateTime.Today)
                .Sum(p => p.AmountPaid);

            // Get this month's revenue
            var thisMonthRevenue = allPayments
                .Where(p => p.PaymentDate.Month == DateTime.Now.Month && p.PaymentDate.Year == DateTime.Now.Year)
                .Sum(p => p.AmountPaid);

            // Get all expenses
            var allExpenses = await _context.Expenses.ToListAsync();
            var totalExpenses = allExpenses.Sum(e => e.Amount);

            // Get today's expenses
            var todayExpenses = allExpenses
                .Where(e => e.Date.Date == DateTime.Today)
                .Sum(e => e.Amount);

            // Get this month's expenses
            var thisMonthExpenses = allExpenses
                .Where(e => e.Date.Month == DateTime.Now.Month && e.Date.Year == DateTime.Now.Year)
                .Sum(e => e.Amount);

            // Get all billings
            var allBillings = await _context.Billings.ToListAsync();
            var outstandingBalance = allBillings.Sum(b => b.Balance);

            var netIncome = totalRevenue - totalExpenses;

            var recentPayments = allPayments
                .OrderByDescending(p => p.PaymentDate)
                .Take(10)
                .ToList();

            var recentExpenses = allExpenses
                .OrderByDescending(e => e.Date)
                .Take(10)
                .ToList();

            ViewBag.TotalRevenue = totalRevenue.ToString("N2");
            ViewBag.TodayRevenue = todayRevenue.ToString("N2");
            ViewBag.ThisMonthRevenue = thisMonthRevenue.ToString("N2");
            ViewBag.TotalExpenses = totalExpenses.ToString("N2");
            ViewBag.TodayExpenses = todayExpenses.ToString("N2");
            ViewBag.ThisMonthExpenses = thisMonthExpenses.ToString("N2");
            ViewBag.OutstandingBalance = outstandingBalance.ToString("N2");
            ViewBag.NetIncome = netIncome.ToString("N2");
            ViewBag.RecentPayments = recentPayments;
            ViewBag.RecentExpenses = recentExpenses;

            return View();
        }

        // ==================== STUDENT BILLING ====================

        // GET: Billing
        public async Task<IActionResult> Index()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                var billings = await _context.Billings
                    .Include(b => b.Student)
                    .Include(b => b.Payments)
                    .Select(b => new
                    {
                        b.BillingID,
                        StudentName = b.Student != null ? (b.Student.FirstName ?? "") + " " + (b.Student.LastName ?? "") : "Unknown",
                        b.SchoolYear,
                        b.FeeType,
                        b.Amount,
                        b.DueDate,
                        b.Balance,
                        TotalPaid = b.Payments != null ? b.Payments.Sum(p => (decimal?)p.AmountPaid) ?? 0 : 0
                    })
                    .ToListAsync();

                return View(billings);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading billings: {ex.Message}");
                return View(new List<dynamic>());
            }
        }

        // GET: Billing/Create
        public async Task<IActionResult> Create()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();

            ViewBag.Students = students;
            return View();
        }

        // POST: Billing/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Billing billing)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            if (ModelState.IsValid)
            {
                billing.Balance = billing.Amount;
                _context.Add(billing);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Bill added successfully!";
                return RedirectToAction(nameof(Index));
            }

            var students = await _context.Students
                .Where(s => s.Status == "Enrolled")
                .Select(s => new { s.StudentID, FullName = (s.FirstName ?? "") + " " + (s.LastName ?? "") })
                .ToListAsync();

            ViewBag.Students = students;
            return View(billing);
        }

        // GET: Billing/MakePayment/5
        public async Task<IActionResult> MakePayment(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var billing = await _context.Billings
                .Include(b => b.Student)
                .FirstOrDefaultAsync(b => b.BillingID == id);

            if (billing == null) return NotFound();

            ViewBag.Billing = billing;
            ViewBag.StudentName = billing.Student != null ? (billing.Student.FirstName ?? "") + " " + (billing.Student.LastName ?? "") : "Unknown";

            return View();
        }

        // POST: Billing/RecordPayment
        [HttpPost]
        public async Task<IActionResult> RecordPayment(int billingId, decimal amountPaid, string referenceNumber)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                var billing = await _context.Billings.FindAsync(billingId);
                if (billing == null) return NotFound();

                var payment = new Payment
                {
                    BillingID = billingId,
                    PaymentDate = DateTime.Now,
                    AmountPaid = amountPaid,
                    ReferenceNumber = referenceNumber ?? "",
                    ReceiptNumber = "REC-" + DateTime.Now.Ticks.ToString()
                };

                _context.Payments.Add(payment);

                billing.Balance -= amountPaid;
                _context.Update(billing);

                await _context.SaveChangesAsync();

                TempData["Success"] = "Payment recorded successfully!";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error recording payment: {ex.Message}");
                TempData["Error"] = "Error recording payment.";
            }

            return RedirectToAction(nameof(Index));
        }

        // ==================== EXPENSES MANAGEMENT ====================

        // GET: Billing/Expenses
        public async Task<IActionResult> Expenses()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                var expensesRaw = await _context.Expenses
                    .OrderByDescending(e => e.Date)
                    .AsNoTracking()
                    .ToListAsync();

                // Create a safe copy with null handling
                var expenses = expensesRaw.Select(e => new Expense
                {
                    ExpenseID = e.ExpenseID,
                    Date = e.Date,
                    Category = e.Category ?? "N/A",
                    Description = e.Description ?? "",
                    Amount = e.Amount,
                    ReceiptNumber = e.ReceiptNumber ?? "",
                    PaidTo = e.PaidTo ?? ""
                }).ToList();

                decimal totalExpenses = 0;
                decimal thisMonthExpenses = 0;

                if (expenses != null && expenses.Any())
                {
                    totalExpenses = expenses.Sum(e => e.Amount);
                    thisMonthExpenses = expenses
                        .Where(e => e.Date.Month == DateTime.Now.Month && e.Date.Year == DateTime.Now.Year)
                        .Sum(e => e.Amount);
                }

                ViewBag.TotalExpenses = totalExpenses.ToString("N2");
                ViewBag.ThisMonthExpenses = thisMonthExpenses.ToString("N2");

                return View(expenses);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in Expenses: {ex.Message}");
                ViewBag.TotalExpenses = "0.00";
                ViewBag.ThisMonthExpenses = "0.00";
                return View(new List<Expense>());
            }
        }

        // GET: Billing/AddExpense
        public IActionResult AddExpense()
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");
            return View();
        }

        // POST: Billing/AddExpense
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddExpense(Expense expense)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            if (ModelState.IsValid)
            {
                expense.Date = expense.Date == default ? DateTime.Now : expense.Date;
                _context.Expenses.Add(expense);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Expense recorded successfully!";
                return RedirectToAction(nameof(Expenses));
            }

            return View(expense);
        }

        // POST: Billing/DeleteExpense
        [HttpPost]
        public async Task<IActionResult> DeleteExpense(int id)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            var expense = await _context.Expenses.FindAsync(id);
            if (expense != null)
            {
                _context.Expenses.Remove(expense);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Expense deleted successfully!";
            }

            return RedirectToAction(nameof(Expenses));
        }

        // ==================== FINANCIAL REPORT ====================

        // GET: Billing/FinancialReport
        public async Task<IActionResult> FinancialReport(DateTime? startDate, DateTime? endDate)
        {
            if (!IsAuthorized()) return RedirectToAction("Login", "Account");

            try
            {
                // Set default dates if not provided
                DateTime start;
                DateTime end;

                if (startDate.HasValue && endDate.HasValue)
                {
                    start = startDate.Value.Date;
                    end = endDate.Value.Date.AddDays(1).AddTicks(-1);
                }
                else
                {
                    // Default to current month
                    start = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
                    end = DateTime.Now;
                }

                // Get all payments within date range
                var payments = await _context.Payments
                    .Where(p => p.PaymentDate >= start && p.PaymentDate <= end)
                    .ToListAsync();

                var totalRevenue = payments.Any() ? payments.Sum(p => p.AmountPaid) : 0;

                // Get all expenses within date range
                var expensesList = await _context.Expenses
                    .Where(e => e.Date >= start && e.Date <= end)
                    .ToListAsync();

                var totalExpenses = expensesList.Any() ? expensesList.Sum(e => e.Amount) : 0;

                var netIncome = totalRevenue - totalExpenses;

                // Group revenue by month
                var monthlyRevenue = payments
                    .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
                    .Select(g => new { Month = g.Key.Month, Year = g.Key.Year, Amount = g.Sum(p => p.AmountPaid) })
                    .OrderBy(g => g.Year).ThenBy(g => g.Month)
                    .ToList();

                // Group expenses by month
                var monthlyExpenses = expensesList
                    .GroupBy(e => new { e.Date.Year, e.Date.Month })
                    .Select(g => new { Month = g.Key.Month, Year = g.Key.Year, Amount = g.Sum(e => e.Amount) })
                    .OrderBy(g => g.Year).ThenBy(g => g.Month)
                    .ToList();

                ViewBag.StartDate = start.ToString("yyyy-MM-dd");
                ViewBag.EndDate = end.ToString("yyyy-MM-dd");
                ViewBag.TotalRevenue = totalRevenue.ToString("N2");
                ViewBag.TotalExpenses = totalExpenses.ToString("N2");
                ViewBag.NetIncome = netIncome.ToString("N2");
                ViewBag.MonthlyRevenue = monthlyRevenue;
                ViewBag.MonthlyExpenses = monthlyExpenses;

                return View();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in FinancialReport: {ex.Message}");
                ViewBag.StartDate = DateTime.Now.ToString("yyyy-MM-dd");
                ViewBag.EndDate = DateTime.Now.ToString("yyyy-MM-dd");
                ViewBag.TotalRevenue = "0.00";
                ViewBag.TotalExpenses = "0.00";
                ViewBag.NetIncome = "0.00";
                ViewBag.MonthlyRevenue = new List<object>();
                ViewBag.MonthlyExpenses = new List<object>();
                return View();
            }
        }
        // GET: Billing/Test
        public async Task<IActionResult> Test()
        {
            // Use raw SQL to avoid entity mapping issues
            var payments = await _context.Payments
                .Select(p => new { p.PaymentID, p.AmountPaid, p.PaymentDate })
                .ToListAsync();
            var totalRevenue = payments.Sum(p => p.AmountPaid);

            var expenses = await _context.Expenses
                .Select(e => new { e.ExpenseID, e.Amount, e.Date })
                .ToListAsync();
            var totalExpenses = expenses.Sum(e => e.Amount);

            var billings = await _context.Billings
                .Select(b => new { b.BillingID, b.Balance })
                .ToListAsync();
            var outstandingBalance = billings.Sum(b => b.Balance);

            return Content($"Payments: {payments.Count}, Revenue: {totalRevenue}\nExpenses: {expenses.Count}, Total: {totalExpenses}\nOutstanding: {outstandingBalance}");
        }

    }
}