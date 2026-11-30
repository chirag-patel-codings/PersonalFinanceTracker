using BCrypt.Net;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using MySql.Data.MySqlClient;
using Org.BouncyCastle.Asn1;
using PersonalFinanceTracker.Contracts;
using PersonalFinanceTracker.Models;
using PersonalFinanceTracker.Models.Authentication;
using PersonalFinanceTracker.Services.Communications;
using PersonalFinanceTracker.Services.Contracts;
using PersonalFinanceTracker.Services.Repository;
using Syncfusion.EJ2.PivotView;
using System.Buffers.Text;
using System.Data;
using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Org.BouncyCastle.Math.EC.ECCurve;

namespace PersonalFinanceTracker.Controllers.Authentication
{

    [Route("auth")]
    public class AuthenticationController : Controller
    {

        IDbConnectionFactory _factory;
        IUserRegistrationRepository _userRegistrationRepository;
        IUserRepository _userRepository;
        IEmailService _emailService;
        IPlaidService _plaidService;

        public AuthenticationController(IDbConnectionFactory factory, IUserRepository userRepository, IUserRegistrationRepository userRegistrationRepository, IEmailService emailService, IPlaidService plaidService)
        {

            _factory = factory;
            _userRepository = userRepository;
            _userRegistrationRepository = userRegistrationRepository;
            _emailService = emailService;
            _plaidService = plaidService;

        }


        /// <summary>
        /// Login Get Request Action - for user's log-in credentials input!
        /// </summary>
        /// <returns></returns>
        [HttpGet("login")]
        [HttpGet("/")]  // Making this default page.
        public IActionResult Login()
        {

            return View();

        }


        /// <summary>
        /// Login Post Request Action - For user's log-in credentials validation.
        /// If credentials matches, then ClaimsIdentity is generated for Security and transactions data being retrieved from all the linked institutes through Plaid!
        /// Otherwise, use is redirected to Log-in Page to provide log-in credentials again!
        /// </summary>
        /// <param name="userLogInDetails">Retrieves the User's input for "Username" and "Password".</param>
        /// <param name="connString">null: for production environment and will be provided for test environment.</param>
        /// <returns></returns>
        [HttpPost("login")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(SessionUser userLogInDetails, string? connString)
        {

            if (ModelState.IsValid)
            {
                SessionUser? requestedUserDetails = _userRepository.GetUserDetailsForLogIn(userLogInDetails.UserNameOrEmail, connString);

                if (requestedUserDetails != null)
                {

                    // Verify password against the database hash
                    if (BCrypt.Net.BCrypt.EnhancedVerify(userLogInDetails.Password, requestedUserDetails.Password))
                    {
                        // Setup identity claims (This generates the secure token context)
                        var claims = new List<Claim>
                        {
                            new Claim(ClaimTypes.NameIdentifier, requestedUserDetails.UserId.ToString()),
                            new Claim(ClaimTypes.Name, requestedUserDetails.UserNameOrEmail),
                            new Claim("CurrencyCode", requestedUserDetails.CurrencyCode),
                            new Claim("CurrencySymbol", requestedUserDetails.CurrencySymbol),
                        };

                        var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);

                        // Issue the encrypted tracking cookie to the browser
                        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, 
                                                        new ClaimsPrincipal(claimsIdentity));
                            
                        if(connString == null)      // NOT TO BE PERFORMED IN TEST MODE!
                        {
                            try
                            {
                                var linkedAccounts = _plaidService.GetPlaidActiveAccountsForUser(requestedUserDetails.UserId ?? 0, connString);
                                await _plaidService.PerformPlaidAccountReconsilation(requestedUserDetails.UserId ?? 0, linkedAccounts, connString);     // Must be the 1st step before data import
                                await _plaidService.ImportAllLinkedAccountsDataForUser(requestedUserDetails.UserId ?? 0, linkedAccounts, connString);
                            }
                            catch (Exception ex)
                            {
                                // Can be performed at next login...
                                return RedirectToAction("Index", "Dashboard");
                            }
                        }

                        return RedirectToAction("Index", "Dashboard");
                    }

                }
            }

            ModelState.AddModelError("", "Invalid username or password!");

            return View(userLogInDetails);

        }


        /// <summary>
        /// Register Get Request Action - To get user's registration details
        /// </summary>
        /// <returns></returns>
        [HttpGet("register")]
        public IActionResult Register()
        {

            return View("UserRegistration", (new UserRegistration()));

        }


        /// <summary>
        /// Register Post Action - To save the user registration details to database.
        /// Upon successful save of the user registration details, an email is sent to user's supplied email for email-verification.
        /// </summary>
        /// <param name="user">Gets the user's registration values.</param>
        /// <param name="connString">null: for production environment and will be provided for test environment.</param>
        /// <returns></returns>
        [HttpPost("register")]
        public IActionResult Register(UserRegistration user, string? connString)
        {

            if (ModelState.IsValid)
            {
                user.PasswordHash = BCrypt.Net.BCrypt.EnhancedHashPassword(user.Password);
                var secureTokenActual = _emailService.GenerateTokenAndHash();
                user.userEmailTokenHash = secureTokenActual.HashToStore;

                if (_userRegistrationRepository.CreateNewUser(user, connString))
                {
                    string emailVerificationLink = $"{Request.Scheme}://{Request.Host}" + "/verifyemail?token=" + secureTokenActual.OriginalBase64;
                    _emailService.SendEmail(user.Email, user.UserName, 1, emailVerificationLink);
                    return RedirectToAction("Login");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, $"The registration can't be performed now.\nPlease try again sometimes later!!!");
                }

            }

            return View("UserRegistration", user);

        }


        // Not implemented yet...
        [HttpGet("accessdenied")]
        public IActionResult AccessDenied()
        {

            return View();

        }


        /// <summary>
        /// Remote Attribute: Checks if the user with same email exists.
        /// </summary>
        /// <param name="email"></param>
        /// <param name="connString">null: for production environment and will be provided for test environment.</param>
        /// <returns>true if user with same email exists otherwise false.</returns>
        /// <remarks>HttpGet("Authentication/UserWithEmailAlreadyExists") has to be like this! So end user can not guess it with 'auth' or trying to access by url</remarks>
        [HttpGet("Authentication/UserWithEmailAlreadyExists")]
        public IActionResult UserWithEmailAlreadyExists(string email, string? connString)
        {
            
            if (Regex.IsMatch(email, APP_CONSTANTS.EMAIL_ADDRESS_VALIDATION_REGEX_PATTERN))
            {
                bool emailAlreadyExists = _userRegistrationRepository.UserWithEmailAlreadyExists(email, connString);

                if (emailAlreadyExists)
                {
                    return Json("User with this Email already exists!");
                }
            }
            else
            {
                return Json(false);
            }

            return Json(true);

        }


        /// <summary>
        /// Remote Attribute: Checks if the user with same Username exits!
        /// </summary>
        /// <param name="userName">Supplied username</param>
        /// <param name="connString">null: for production environment and will be provided for test environment.</param>
        /// <returns>true if user with same username exists otherwise false.</returns>
        [HttpGet("Authentication/UserWithSameUserNameExists")]
        public IActionResult UserWithSameUserNameExists(string userName, string? connString)
        {

            if(userName.Length > 11)
            {
                bool userNameAlreadyExists = _userRegistrationRepository.UserWithSameUserNameExists(userName, connString);

                if (userNameAlreadyExists)
                {
                    return Json("User with this Username already exists!");
                }
            }
            else
            {
                return Json(false);
            }

            return Json(true);

        }


        /// <summary>
        /// Logout Get Action - Performs sign-out by deleting the authentication ticket (often stored in an encrypted cookie).
        /// Tells the browser to delete or expire the authentication cookie.
        /// </summary>
        /// <returns>Redirects to the "Login" Action of the "Authentication" controller.</returns>
        [HttpGet("/Authentication/Logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            
            await PerformSignOutAsync();
            return RedirectToAction("Login", "Authentication");

        }


        /// <summary>
        /// Called when the browser's window is closed without user's signout.
        /// </summary>
        /// <returns>OK response for the beacon</returns>
        /// <remarks>On browser window close (Works on Edge but NOT on Chrome. NOT PERFECT BUT WORKS!!!)</remarks>
        [HttpPost("/Authentication/WindowClosedLogout")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> WindowClosedLogout()
        {

            await PerformSignOutAsync();
            return Ok(); // Clean 200 OK response for the beacon

        }


        /// <summary>
        /// Clears the Authentication Cookie, Clears the User Principal & Notifies Authentication Handlers.
        /// </summary>
        /// <returns></returns>
        private async Task PerformSignOutAsync()
        {
            // Remove the tracking cookie
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        }

    }

}
