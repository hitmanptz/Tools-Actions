using System;
using DuelGame;

public class CPHInline
{
    private DuelSession game;

    public void Init()
    {
        game = new DuelSession(
            (message, bot, fallback) => CPH.SendMessage(message, bot, fallback),
            key =>
            {
                int wins = CPH.GetGlobalVar<int>(key, true) + 1;
                CPH.SetGlobalVar(key, wins, true);
                return wins;
            },
            message => CPH.LogError("[Duel Game] " + message));
    }

    public void Dispose() => game?.Dispose();

    public bool Execute()
    {
        game.Open();
        return true;
    }

    public bool Challenge() => game.Challenge(Player(), Arg("input0"));
    public bool Accept() => game.Accept(Player());
    public bool Reject() => game.Reject(Player());

    private string Player()
    {
        var login = Arg("userName");
        return string.IsNullOrWhiteSpace(login) ? Arg("user") : login;
    }

    private string Arg(string key) => CPH.TryGetArg<string>(key, out var value) ? value : "";
}
