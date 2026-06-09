namespace Axiom.Domain.GameObjects;

public class TerritoryState
{
    public string MapPolygonId { get; set; } = string.Empty;
    public string OwnerConnectionId { get; set; } = string.Empty; // Reference to Player
    public bool IsCapital { get; set; }
    public int ConquerCount { get; set; }
    
    public int PointValue 
    {
        get 
        {
            if (IsCapital) return 1000;
            if (ConquerCount >= 2) return 400;
            return 200;
        }
    }
}
