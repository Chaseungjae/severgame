using System;

namespace MiniParty.Server.Games;

/// <summary>
/// 리듬 대결 (RhythmGame). 각 PC 가 자기 오디오 시계로 노트를 판정해 보낸다 (지연과 무관하게 공정하도록).
/// 서버는 같은 시드로 채보(노트 시각)를 만들어 노트 번호·중복 판정·등급과 오차가 맞는지, 너무 이른 판정이 아닌지 검사하고,
/// 점수·최대 콤보를 직접 센다. 클라이언트의 최종 점수가 서버 값과 다르면 서버 값으로 바꿔 상대에게 보낸다.
/// 둘 다 Final 이 오면 점수 → 최대 콤보 → 추첨 순으로 판정. 곡이 끝나고 8초 안에 Final 이 안 오면 서버가 센 값으로 판정.
/// </summary>
internal sealed class RhythmRules : RoundRules
{
    const float Perfect = 0.045f, Great = 0.09f, Good = 0.14f;
    static readonly float[] Window = { Perfect, Great, Good };
    const double ClockSlack = 1.0;   // 서버 시계와 클라이언트 곡 시계의 차이 허용
    const double FinalTimeout = 8.0;

    readonly float[] times;
    readonly float endTime;
    readonly bool[][] judged = new bool[2][];
    readonly int[] points = new int[2], comboNow = new int[2], maxCombo = new int[2], judgedCount = new int[2];
    readonly int[,] grades = new int[2, 4];
    readonly bool[] hasFinal = new bool[2];

    public RhythmRules(IRoundHost host) : base(host)
    {
        times = ActionProtocol.Rhythm.NoteTimes(host.Seed);
        endTime = times[times.Length - 1] + ActionProtocol.Rhythm.EndPad;
        judged[0] = new bool[times.Length];
        judged[1] = new bool[times.Length];
    }

    /// <summary>서버가 보는 곡 위치 (클라이언트는 시작 후 0.4초 뒤에 곡을 튼다).</summary>
    double SongTime => Elapsed - ActionProtocol.Rhythm.StartDelay;

    public override Verdict OnPlayerAction(int p, int kind, ref int a, ref float f, out string why)
    {
        if (hasFinal[p]) return Reject(out why, "Final 이후 입력");
        switch (kind)
        {
            case ActionProtocol.Rhythm.Judge:
            {
                int i = a / 4, grade = a % 4;
                if (a < 0 || i >= times.Length) return Reject(out why, $"없는 노트 {i}");
                if (judged[p][i]) return Reject(out why, $"노트 {i} 이미 판정됨");
                if (grade < ActionProtocol.Rhythm.Miss)
                {
                    if (Math.Abs(f) > Window[grade] + 0.001f) return Reject(out why, $"오차 {f * 1000:0}ms 는 {Name(grade)} 가 아님");
                    if (SongTime + ClockSlack < times[i] - Good) return Reject(out why, $"노트 {i}({times[i]:0.00}초)를 서버 {SongTime:0.00}초에 침 — 너무 이름");
                }
                else if (SongTime + ClockSlack < times[i] + Good) return Reject(out why, $"노트 {i}({times[i]:0.00}초)가 아직 안 지났는데 MISS");

                judged[p][i] = true;
                judgedCount[p]++;
                grades[p, grade]++;
                points[p] += ActionProtocol.Rhythm.GradeScore[grade];
                if (grade < ActionProtocol.Rhythm.Miss) maxCombo[p] = Math.Max(maxCombo[p], ++comboNow[p]);
                else comboNow[p] = 0;
                return Relay(out why);
            }

            case ActionProtocol.Rhythm.Final:
            {
                if (SongTime + ClockSlack < endTime) return Reject(out why, $"곡이 끝나기 전 Final (서버 {SongTime:0.0}초, 끝 {endTime:0.0}초)");
                int combo = (int)Math.Round(f);
                if (a != points[p] || combo != maxCombo[p])
                {
                    Host.Note($"P{p + 1} 보고 {a}점·{combo}콤보 ≠ 서버 {points[p]}점·{maxCombo[p]}콤보 → 서버 값 사용");
                    a = points[p];
                    f = maxCombo[p];
                }
                if (judgedCount[p] < times.Length) Host.Note($"P{p + 1} 판정 안 된 노트 {times.Length - judgedCount[p]}개 (0점)");
                hasFinal[p] = true;
                Host.Note($"P{p + 1} 끝: {Summary(p)}");
                if (hasFinal[0] && hasFinal[1]) Decide("");
                return Relay(out why);
            }

            default:
                return Reject(out why, $"리듬 대결에 없는 액션 {kind}");
        }
    }

    static string Name(int grade) => grade switch { 0 => "PERFECT", 1 => "GREAT", 2 => "GOOD", _ => "MISS" };

    string Summary(int p) =>
        $"{points[p]}점, 최대 {maxCombo[p]}콤보 (P {grades[p, 0]} / GR {grades[p, 1]} / GD {grades[p, 2]} / M {grades[p, 3]})";

    void Decide(string prefix)
    {
        string score = $"{prefix}{points[0]}점 : {points[1]}점";
        if (points[0] != points[1]) Win(points[0] > points[1] ? 0 : 1, score);
        else if (maxCombo[0] != maxCombo[1]) Win(maxCombo[0] > maxCombo[1] ? 0 : 1, $"{score}, 최대 콤보 {maxCombo[0]} : {maxCombo[1]}");
        else Win(Host.Seed % 2, $"{score}, 콤보도 같음 → 추첨");
    }

    protected override void OnTick(double dt)
    {
        if (SongTime < endTime + FinalTimeout) return;
        for (int p = 0; p < 2; p++)
            if (!hasFinal[p]) Host.Note($"P{p + 1} Final 이 안 옴 — 서버가 센 {Summary(p)} 로 처리");
        Decide("시간 초과, ");
    }
}
