namespace Axiom.Server.Controllers;

using Axiom.Domain.Entities;
using Axiom.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

public class LoginRequest { public string Username { get; set; } = ""; public string Password { get; set; } = ""; }
public class AuthResponse { public int Id { get; set; } public string Username { get; set; } = ""; }

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    
    public AuthController(IUnitOfWork uow) { _uow = uow; }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] LoginRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
            return BadRequest("Jméno a heslo jsou povinné.");
            
        var existing = (await _uow.Users.GetAllAsync()).FirstOrDefault(u => u.Username == req.Username);
        if (existing != null)
            return Conflict("Uživatel s tímto jménem již existuje.");
            
        var user = new User
        {
            Username = req.Username,
            PasswordHash = HashPassword(req.Password)
        };
        
        await _uow.Users.AddAsync(user);
        await _uow.CommitAsync();
        
        return Ok(new AuthResponse { Id = user.Id, Username = user.Username });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var users = await _uow.Users.GetAllAsync();
        var user = users.FirstOrDefault(u => u.Username == req.Username);
        
        if (user == null || user.PasswordHash != HashPassword(req.Password))
            return Unauthorized("Špatné jméno nebo heslo.");
        
        return Ok(new AuthResponse { Id = user.Id, Username = user.Username });
    }

    private string HashPassword(string password)
    {
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }
}
