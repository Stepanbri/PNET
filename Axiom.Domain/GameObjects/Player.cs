namespace Axiom.Domain.GameObjects;

public class Player
{
    public string ConnectionId { get; set; } = string.Empty; // SignalR Connection ID
    public string Nickname { get; set; } = string.Empty;
    public string Color { get; set; } = string.Empty;
    public int Score { get; set; }
    public bool IsHost { get; set; }
    public bool IsDisconnected { get; set; }
    public bool IsDead { get; set; }
    
    // Optional: reference to user if logged in, but not strictly required
    public int? UserId { get; set; }
}
