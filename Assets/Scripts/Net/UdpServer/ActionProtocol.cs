// Pure C# (no UnityEngine): compiled by both Unity and the UDP game server (UdpGameServer/).
namespace MiniParty
{
    /// <summary>
    /// 4조(액션·이동) 미니게임의 액션 규격. 게임 스크립트(Assets/Scripts/MiniGames/Group4_Action)가 보내는 값과
    /// 서버 규칙(UdpGameServer/Games/Action)이 읽는 값이 같아야 하므로 서버와 Unity 가 이 파일을 같이 컴파일한다.
    /// 게임 스크립트의 액션 번호·판 생성 방식을 바꾸면 여기도 같이 바꿀 것.
    /// UDP 게임 서버에서는 서버가 방장이다: 승자(KindWinner)는 서버가 보낸다.
    /// </summary>
    public static class ActionProtocol
    {
        // MiniGameRegistry.Games indices (1조 6 + 2조 5 + 3조 5 games come first)
        public const int StairsIndex = 16, ArrowsIndex = 17, ShurikenIndex = 18, BambooIndex = 19, SnakeIndex = 20, RhythmIndex = 21;
        public static readonly int[] Games = { StairsIndex, ArrowsIndex, ShurikenIndex, BambooIndex, SnakeIndex, RhythmIndex };

        /// <summary>100층 도전 (StairsGame).</summary>
        public static class Stairs
        {
            public const int Step = 1;  // A = 오른 칸 * 2 + 방향 비트 (1 = 오른쪽)
            public const int Miss = 2;  // A = 누른 방향 비트 (헛디딤)
            public const int Floors = 100;
            public const float Stun = 0.5f;

            /// <summary>dirs[i] = 칸 i-1 → i 의 방향 (+1 / -1). StairsGame.Build 와 같은 순서로 rng 를 쓴다.</summary>
            public static int[] Dirs(int seed)
            {
                var rng = new System.Random(seed);
                var dirs = new int[Floors + 1];
                dirs[1] = 1;
                for (int i = 2; i <= Floors; i++)
                    dirs[i] = rng.NextDouble() < 0.35 ? -dirs[i - 1] : dirs[i - 1];
                return dirs;
            }
        }

        /// <summary>방향키 입력 대결 (ArrowGame).</summary>
        public static class Arrows
        {
            public const int Key = 1;   // A = 줄 * 100 + 칸 (실수면 칸 0), F = 1 이면 실수
            public static readonly int[] Lengths = { 4, 5, 5, 6, 7, 8, 9 };
            public const float Stun = 0.4f;
        }

        /// <summary>표창 막기 (ShurikenGame). 시각은 각 PC 가 게임 시작(Running)부터 잰 초.</summary>
        public static class Shuriken
        {
            public const int Deflect = 1; // A = 표창 번호
            public const int Hit = 2;     // A = 표창 번호, F = 남은 목숨
            public const int Out = 3;     // A = 표창 번호 (마지막 목숨)
            public const int Count = 250, Lives = 3;
            public const float Arena = 300f, ZoneOuter = 140f, ZoneInner = 50f, HitRadius = 40f;

            /// <summary>표창 i 가 나오는 시각·속도·방향. ShurikenGame.Build 와 같은 순서로 rng 를 쓴다.</summary>
            public static void Schedule(int seed, out float[] spawnAt, out float[] speed, out int[] dir)
            {
                var rng = new System.Random(seed);
                spawnAt = new float[Count];
                speed = new float[Count];
                dir = new int[Count];
                float t = 1.0f;
                for (int i = 0; i < Count; i++)
                {
                    spawnAt[i] = t;
                    speed[i] = System.Math.Min(210f + i * 6f, 620f);
                    dir[i] = rng.Next(4);
                    t += System.Math.Max(0.32f, 0.95f - i * 0.018f) * (0.8f + (float)rng.NextDouble() * 0.4f);
                }
            }
        }

        /// <summary>죽림고수 (BambooGame). 시각은 각 PC 가 게임 시작(Running)부터 잰 초.</summary>
        public static class Bamboo
        {
            public const int Hit = 1;   // A = 남은 목숨
            public const int Out = 2;   // A = 버틴 시간 * 10
            public const int Spawn = 3; // A = 창 번호, F = 날아가는 각도 (상대 화면 표시용)
            public const int Pos = 4;   // A = (x + 2000) * 10000 + (y + 2000) (상대 화면 표시용)
            public const int Count = 320, Lives = 3;
            public const float Invincible = 1.2f, Grace = 0.5f;
            public const float MaxX = 640f / 2 - 26, MaxY = 600f / 2 - 30;

            /// <summary>창 i 가 나오는 시각. BambooGame.Build 와 같은 순서로 rng 를 쓴다.</summary>
            public static float[] SpawnTimes(int seed)
            {
                var rng = new System.Random(seed);
                var spawnAt = new float[Count];
                float t = 1.2f;
                for (int i = 0; i < Count; i++)
                {
                    spawnAt[i] = t;
                    rng.Next(4);       // side
                    rng.NextDouble();  // along
                    rng.NextDouble();  // spread
                    bool pair = i > 20 && i % 6 == 0;
                    t += pair ? 0.05f : System.Math.Max(0.2f, 0.8f - i * 0.011f) * (0.75f + (float)rng.NextDouble() * 0.5f);
                }
                return spawnAt;
            }
        }

        /// <summary>
        /// 스네이크 대결 (SnakeGame). 서버가 판을 진행한다: 0.11초마다 Tick(두 뱀의 방향)을 보내고,
        /// 두 PC 와 서버가 같은 규칙·같은 시드(사과)로 똑같이 계산한다. 승자는 서버가 정한다.
        /// </summary>
        public static class Snake
        {
            public const int Tick = 1; // 시스템(Player -1): A = 틱 번호 * 16 + P1 방향 * 4 + P2 방향 (0 위 1 오른쪽 2 아래 3 왼쪽)
            public const int Dir = 2;  // A = 바꾸려는 방향 (서버가 받아 다음 틱에 반영, 상대에게 중계하지 않음)
            public const int W = 28, H = 17, Apples = 3;
            public const float TickTime = 0.11f, Duration = 60f;
        }

        /// <summary>리듬 대결 (RhythmGame, 채보는 RhythmSynth.MakeChart).</summary>
        public static class Rhythm
        {
            public const int Judge = 1; // A = 노트 번호 * 4 + 등급 (0 PERFECT .. 3 MISS), F = 노트 시각 - 누른 시각
            public const int Final = 2; // A = 점수, F = 최대 콤보
            public const int Miss = 3;
            public static readonly int[] GradeScore = { 300, 200, 100, 0 };

            public const float Bpm = 132f;
            public const int Bars = 16, LeadInBars = 1;
            public const float StartDelay = 0.4f; // OnBegin 이후 곡이 시작하기까지
            public const float EndPad = 1.2f;     // 마지막 노트 뒤 Final 을 보내기까지
            static float Sixteenth => 60f / Bpm / 4f;

            /// <summary>노트 시각(초, 곡 기준). RhythmSynth.MakeChart 와 같은 순서로 rng 를 쓴다 (레인은 버림).</summary>
            public static float[] NoteTimes(int seed)
            {
                var rng = new System.Random(seed);
                var times = new System.Collections.Generic.List<float>();
                int lastLane = -1;
                for (int bar = 0; bar < Bars; bar++)
                {
                    for (int step = 0; step < 16; step++)
                    {
                        bool place;
                        if (bar < 4) place = step % 4 == 0;
                        else if (bar < 8) place = step % 2 == 0 && (step % 4 == 0 || rng.NextDouble() < 0.7);
                        else if (bar < 12) place = step % 2 == 0 || rng.NextDouble() < 0.3;
                        else place = step % 2 == 0 || rng.NextDouble() < 0.55;
                        if (!place) continue;

                        float time = (LeadInBars * 16 + bar * 16 + step) * Sixteenth;
                        int lane = rng.Next(4);
                        if (lane == lastLane) lane = (lane + 1 + rng.Next(3)) % 4;
                        times.Add(time);
                        lastLane = lane;

                        if (bar >= 8 && step % 8 == 0 && rng.NextDouble() < 0.6) times.Add(time);
                    }
                }
                return times.ToArray();
            }
        }
    }
}
