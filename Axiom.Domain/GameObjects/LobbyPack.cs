namespace Axiom.Domain.GameObjects;

/// <summary>
/// Souhrn balíčku otázek přidaného do lobby. Slouží jen pro zobrazení v UI
/// (název, kategorie a počty otázek dle typu); posílá se klientům v <c>LobbyUpdated</c>.
/// </summary>
public class LobbyPack
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int RozstrelCount { get; set; }
    public int VyberCount { get; set; }
    public int StemCount { get; set; }
    public int TotalCount { get; set; }
}
