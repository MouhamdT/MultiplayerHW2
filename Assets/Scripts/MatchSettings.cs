using System.Collections.Generic;
using Fusion;

//same order as the names below
public enum MatchMode
{
    BlockWar,
    Deathmatch
}

public enum MatchMap
{
    Nebula,
    RedPlanet
}

//mode and map are saved on the photon session so the lobby can see and filter them
public static class MatchSettings
{
    private const string ModeKey = "mode";
    private const string MapKey = "map";

    public static readonly List<string> ModeNames = new List<string> { "Block War", "Deathmatch" };
    public static readonly List<string> MapNames = new List<string> { "Nebula", "Red Planet" };

    public static Dictionary<string, SessionProperty> CreateProperties(MatchMode mode, MatchMap map)
    {
        return new Dictionary<string, SessionProperty>
        {
            { ModeKey, (int)mode },
            { MapKey, (int)map }
        };
    }

    public static MatchMode GetMode(SessionInfo session)
    {
        return (MatchMode)GetValue(session, ModeKey);
    }

    public static MatchMap GetMap(SessionInfo session)
    {
        return (MatchMap)GetValue(session, MapKey);
    }

    public static string GetDescription(SessionInfo session)
    {
        return $"{ModeNames[(int)GetMode(session)]} - {MapNames[(int)GetMap(session)]}";
    }

    private static int GetValue(SessionInfo session, string key)
    {
        if (session.Properties != null && session.Properties.TryGetValue(key, out SessionProperty value))
        {
            return (int)value;
        }
        return 0;
    }
}
