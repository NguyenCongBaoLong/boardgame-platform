using BoardGame.Engine.Cards;

namespace BoardGame.Engine.Models;

public sealed class PlayerState
{
    public string PlayerId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string ReconnectToken { get; set; } = string.Empty;
    public bool IsHost { get; set; }
    public bool IsBot { get; set; }
    public bool IsAlive { get; set; } = true;
    public bool IsConnected { get; set; } = true;
    public List<Card> Hand { get; set; } = [];
}
