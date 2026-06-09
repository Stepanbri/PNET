namespace Axiom.Client.Services;

using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

public class AuthService
{
    private readonly HttpClient _http;

    public int? UserId { get; private set; }
    public string? Username { get; private set; }
    public bool IsLoggedIn => UserId.HasValue;

    public AuthService(HttpClient http)
    {
        _http = http;
    }

    public async Task<string?> RegisterAsync(string username, string password)
    {
        var resp = await _http.PostAsJsonAsync("api/auth/register", new { Username = username, Password = password });
        if (resp.IsSuccessStatusCode)
        {
            var data = await resp.Content.ReadFromJsonAsync<AuthResponse>();
            if (data != null) { UserId = data.Id; Username = data.Username; }
            return null;
        }
        return await resp.Content.ReadAsStringAsync();
    }

    public async Task<string?> LoginAsync(string username, string password)
    {
        var resp = await _http.PostAsJsonAsync("api/auth/login", new { Username = username, Password = password });
        if (resp.IsSuccessStatusCode)
        {
            var data = await resp.Content.ReadFromJsonAsync<AuthResponse>();
            if (data != null) { UserId = data.Id; Username = data.Username; }
            return null;
        }
        return await resp.Content.ReadAsStringAsync();
    }

    public void Logout()
    {
        UserId = null;
        Username = null;
    }

    private class AuthResponse { public int Id { get; set; } public string Username { get; set; } = ""; }
}
