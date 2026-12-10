namespace BoardGame.Engine;

public interface IRandomProvider
{
    int Next(int maxValue);
}

public sealed class SystemRandomProvider : IRandomProvider
{
    public int Next(int maxValue) => Random.Shared.Next(maxValue);
}
