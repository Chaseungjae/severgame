using System;
using System.Collections.Generic;

namespace MiniParty.Server.Games;

/// <summary>
/// 스네이크 대결 (SnakeGame) — 서버가 판을 진행한다 (원래 방장이 하던 일).
/// 0.11초마다 두 뱀의 다음 방향을 정해 Tick 으로 보내고, 서버도 같은 규칙으로 이동·사과·충돌을 계산해
/// 죽음(벽·몸·머리끼리)이나 60초 종료 때 승자를 정한다. 두 PC 는 Tick 을 받아 똑같이 계산하므로 화면이 서버와 같다.
/// 클라이언트의 방향 입력(Dir)은 원래 방장처럼 최대 2개까지 쌓아 두고 틱마다 하나씩 쓴다 (같은 방향·반대 방향은 무시).
/// 사과 위치는 System.Random(시드) — 서버(.NET)와 Unity(Mono)가 같은 수열을 낸다.
/// </summary>
internal sealed class SnakeRules : RoundRules
{
    const int W = ActionProtocol.Snake.W, H = ActionProtocol.Snake.H;
    const float TickTime = ActionProtocol.Snake.TickTime, Duration = ActionProtocol.Snake.Duration;
    const int MaxTicksPerUpdate = 3; // 서버가 잠깐 멈췄다 돌아와도 틱을 한꺼번에 쏟지 않게

    // grid y grows downward: 0 = up (SnakeGame.Step 과 같은 순서)
    static readonly (int x, int y)[] Step = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    readonly List<(int x, int y)>[] bodies = { new(), new() };
    readonly int[] dirs = { 1, 3 };
    readonly bool[] dead = new bool[2];
    readonly List<(int x, int y)> apples = new();
    readonly Queue<int>[] pending = { new(), new() };
    readonly RateLimit[] limits = { new(30), new(30) };
    readonly int[] eaten = new int[2];
    readonly Random rng;
    int tick;
    double timer;

    public SnakeRules(IRoundHost host) : base(host)
    {
        rng = new Random(host.Seed);
        for (int i = 0; i < 3; i++)
        {
            bodies[0].Add((5 - i, 5));
            bodies[1].Add((W - 6 + i, H - 6));
        }
        for (int i = 0; i < ActionProtocol.Snake.Apples; i++) SpawnApple();
    }

    public override void Begin() =>
        Host.Note($"스네이크 시작 — 사과 {string.Join(" ", apples.ConvertAll(a => $"({a.x},{a.y})"))}");

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (kind != ActionProtocol.Snake.Dir) return Reject(out why, $"스네이크에서 클라이언트가 보낼 수 없는 액션 {kind} (틱은 서버가 보냄)");
        if (a < 0 || a > 3) return Reject(out why, $"없는 방향 {a}");
        if (dead[p]) return Reject(out why, "이미 죽은 뱀");
        if (!limits[p].Allow(Host.Now)) return Reject(out why, "방향 입력이 너무 잦음");
        Queue(p, a);
        return Consumed(out why);
    }

    /// <summary>SnakeGame.Queue 와 같은 규칙.</summary>
    void Queue(int p, int d)
    {
        if (pending[p].Count >= 2) return;
        int last = dirs[p];
        foreach (int q in pending[p]) last = q;
        if (d == last || d == (last + 2) % 4) return;
        pending[p].Enqueue(d);
    }

    protected override void OnTick(double dt)
    {
        timer += dt;
        for (int n = 0; n < MaxTicksPerUpdate && timer >= TickTime && !Decided; n++)
        {
            timer -= TickTime;
            int n0 = pending[0].Count > 0 ? pending[0].Dequeue() : dirs[0];
            int n1 = pending[1].Count > 0 ? pending[1].Dequeue() : dirs[1];
            tick++;
            Host.Broadcast(ActionProtocol.Snake.Tick, tick * 16 + n0 * 4 + n1);

            // SnakeGame.OnAction(ActTick) 와 같은 계산
            if (n0 != (dirs[0] + 2) % 4) dirs[0] = n0;
            if (n1 != (dirs[1] + 2) % 4) dirs[1] = n1;
            Advance();
            Judge();
        }
        if (timer > TickTime) timer = TickTime;
    }

    bool Occupied((int x, int y) c) => bodies[0].Contains(c) || bodies[1].Contains(c) || apples.Contains(c);

    void SpawnApple()
    {
        for (int tries = 0; tries < 500; tries++)
        {
            int x = rng.Next(W);
            int y = rng.Next(H);
            if (Occupied((x, y))) continue;
            apples.Add((x, y));
            return;
        }
    }

    static bool Inside((int x, int y) c) => c.x >= 0 && c.y >= 0 && c.x < W && c.y < H;

    /// <summary>SnakeGame.Advance 와 같은 순서 (꼬리 먼저 → 충돌 → 머리 추가 → 사과).</summary>
    void Advance()
    {
        var heads = new (int x, int y)[2];
        var eats = new bool[2];
        for (int p = 0; p < 2; p++)
        {
            if (dead[p]) continue;
            var h = bodies[p][0];
            heads[p] = (h.x + Step[dirs[p]].x, h.y + Step[dirs[p]].y);
            eats[p] = apples.Contains(heads[p]);
        }
        for (int p = 0; p < 2; p++)
            if (!dead[p] && !eats[p]) bodies[p].RemoveAt(bodies[p].Count - 1);

        var crash = new bool[2];
        var cause = new string[2];
        for (int p = 0; p < 2; p++)
        {
            if (dead[p]) continue;
            var h = heads[p];
            if (!Inside(h)) { crash[p] = true; cause[p] = "벽"; }
            else if (bodies[p].Contains(h)) { crash[p] = true; cause[p] = "자기 몸"; }
            else if (bodies[1 - p].Contains(h)) { crash[p] = true; cause[p] = "상대 몸"; }
        }
        if (!dead[0] && !dead[1])
        {
            bool headOn = heads[0] == heads[1];
            bool swap = heads[0] == bodies[1][0] && heads[1] == bodies[0][0];
            if (headOn || swap)
            {
                crash[0] = crash[1] = true;
                cause[0] = cause[1] = "머리끼리";
            }
        }

        for (int p = 0; p < 2; p++)
        {
            if (dead[p]) continue;
            if (crash[p])
            {
                dead[p] = true;
                Host.Note($"P{p + 1} 충돌({cause[p]}) — {tick}틱 ({tick * TickTime:0.0}초), 길이 {bodies[p].Count}");
                continue;
            }
            bodies[p].Insert(0, heads[p]);
            if (eats[p])
            {
                eaten[p]++;
                apples.Remove(heads[p]);
                SpawnApple();
            }
        }
    }

    /// <summary>원래 방장 코드(SnakeGame.Advance 끝부분)와 같은 판정.</summary>
    void Judge()
    {
        string lengths = $"길이 {bodies[0].Count} : {bodies[1].Count} (사과 {eaten[0]} : {eaten[1]}, {tick}틱)";
        if (dead[0] || dead[1])
        {
            if (dead[0] && dead[1]) WinByLength($"둘 다 충돌, {lengths}");
            else Win(dead[0] ? 1 : 0, $"P{(dead[0] ? 1 : 2)} 충돌, {lengths}");
        }
        else if (tick * TickTime >= Duration) WinByLength($"60초 종료, {lengths}");
    }

    void WinByLength(string reason)
    {
        if (bodies[0].Count != bodies[1].Count) Win(bodies[0].Count > bodies[1].Count ? 0 : 1, reason);
        else Win(Host.Seed % 2, reason + " → 같은 길이, 추첨");
    }
}
