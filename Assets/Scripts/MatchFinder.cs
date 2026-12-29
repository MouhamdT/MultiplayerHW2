using System;
using System.Collections.Generic;
using Fusion;
using UnityEngine;

//looks for an open room with the mode and map the player picked
public class MatchFinder : MonoBehaviour
{
    [SerializeField] private float mapSearchTime = 10f;
    [SerializeField] private float anyMapSearchTime = 5f;

    public event Action<string> OnRoomFound;
    public event Action OnMapFilterDropped;
    public event Action OnNothingFound;

    public bool IsSearching { get; private set; }

    private readonly List<SessionInfo> sessions = new List<SessionInfo>();
    private MatchMode mode;
    private MatchMap map;
    private bool useMapFilter;
    private float timeLeft;

    public void StartSearch(MatchMode wantedMode, MatchMap wantedMap)
    {
        mode = wantedMode;
        map = wantedMap;
        useMapFilter = true;
        timeLeft = mapSearchTime;
        IsSearching = true;
        TryFindRoom();
    }

    public void StopSearch()
    {
        IsSearching = false;
    }

    //photon sends the full list every time a room changes so check it again
    public void SetSessions(List<SessionInfo> sessionList)
    {
        sessions.Clear();
        sessions.AddRange(sessionList);

        if (IsSearching)
        {
            TryFindRoom();
        }
    }

    //old rooms are not relevant after we leave the lobby
    public void Clear()
    {
        StopSearch();
        sessions.Clear();
    }

    //only counts the time, the rooms are checked when the list changes
    private void Update()
    {
        if (!IsSearching)
        {
            return;
        }

        timeLeft -= Time.deltaTime;
        if (timeLeft > 0f)
        {
            return;
        }

        if (useMapFilter)
        {
            //no room with this map so any map is fine now, the mode filter always stays
            useMapFilter = false;
            timeLeft = anyMapSearchTime;
            OnMapFilterDropped?.Invoke();
            TryFindRoom();
            return;
        }

        StopSearch();
        OnNothingFound?.Invoke();
    }

    private void TryFindRoom()
    {
        foreach (SessionInfo session in sessions)
        {
            if (IsMatch(session))
            {
                StopSearch();
                OnRoomFound?.Invoke(session.Name);
                return;
            }
        }
    }

    private bool IsMatch(SessionInfo session)
    {
        if (!session.IsOpen || session.PlayerCount >= session.MaxPlayers)
        {
            return false;
        }

        if (MatchSettings.GetMode(session) != mode)
        {
            return false;
        }

        return !useMapFilter || MatchSettings.GetMap(session) == map;
    }
}
