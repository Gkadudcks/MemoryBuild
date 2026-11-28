// 시뮬레이터 만들기: 시나리오마다 시범 → 학습 → 시험 → 진단 → 맵 검사를 C# 코어로 돌리고,
// 턴별 기록(Replay)을 JSON 으로 template.html 에 넣어 TeachAI_시뮬레이터.html 한 파일로 만든다.
// HTML 은 기록을 재생만 한다 (엔진은 C# 하나). 종료 코드 = 기대와 다른 시나리오 수.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using TeachAI.Core;

namespace TeachAI.Simulator
{
    internal static class Program
    {
        private static int Main()
        {
            // bin/Debug/net8.0 → Tools/TeachAI
            string here = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
            string template = File.ReadAllText(Path.Combine(here, "Simulator", "template.html"));

            var scenarios = Scenarios.All();
            var data = new List<object>();
            int mismatches = 0;
            foreach (var sc in scenarios)
            {
                var (json, ok, line) = Run(sc);
                data.Add(json);
                if (!ok) mismatches++;
                Console.WriteLine((ok ? "✔ " : "✘ ") + sc.Section + " — " + sc.Title + " | " + line);
            }

            var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            string payload = JsonSerializer.Serialize(data, options).Replace("</", "<\\/");
            string output = Path.Combine(here, "TeachAI_시뮬레이터.html");
            File.WriteAllText(output, template.Replace("/*DATA*/null", payload));
            Console.WriteLine("만듦: " + output + " (" + scenarios.Length + "개 시나리오, 기대와 다름 " + mismatches + "개)");
            return mismatches;
        }

        private static (object json, bool ok, string line) Run(Scenario sc)
        {
            var user = GridMap.Parse(sc.User);
            var test = GridMap.Parse(sc.Test);
            RequireSameWalls(sc, user, test);

            Demonstration demo;
            try { demo = Teach(user, sc.Teach); }
            catch (InvalidOperationException e) { throw new InvalidOperationException(sc.Title + ": " + e.Message, e); }
            var model = Learner.Learn(demo);
            var book = model.Knowledge;
            var run = Agent.Run(test, model);
            var truthRun = Agent.Run(test, new LearnedModel(KnowledgeBook.Truth(), model.Habits));
            var plainRun = Agent.Run(test, new LearnedModel(book, HabitProfile.Empty));
            var diag = run.Success ? null : Diagnoser.Diagnose(test, model);
            var validation = MapValidator.Validate(test);

            bool ok = run.Success == sc.ExpectSuccess && truthRun.Success &&
                      (sc.ExpectCulprits == null || (diag != null && new HashSet<CellType>(diag.Culprits).SetEquals(sc.ExpectCulprits)));
            var truthBook = KnowledgeBook.Truth();
            string wrong = string.Join(",", CellTypes.Learnable.Where(t => !book.Get(t).Equals(truthBook.Get(t))));
            string line = run + " | 틀린 사전 [" + wrong + "]" + (diag != null ? " | 원인 " + string.Join(",", diag.Culprits) : "") +
                          " | 습관 없이 " + plainRun.Turns + "턴, 같은 길 " + plainRun.Trail.SequenceEqual(run.Trail) +
                          " | 검사 " + (validation.IsValid ? "통과" : string.Join(",", validation.Errors.Select(e => e.Code + (e.Kind.HasValue ? "(" + e.Kind + ")" : ""))));

            var truth = KnowledgeBook.Truth();
            var json = new
            {
                section = sc.Section, title = sc.Title, desc = sc.Desc, ok,
                expect = new { success = sc.ExpectSuccess, culprits = sc.ExpectCulprits?.Select(CellTypes.Name).ToArray() },
                user = MapJson(user), test = MapJson(test),
                demo = new { turns = demo.TurnsUsed, maxTurns = StepCounter.MaxDemoTurns(user), baseTurns = StepCounter.BaseTurns(user), frames = Frames(user, Replay.OfDemo(demo)) },
                book = CellTypes.Learnable.Select(t => new
                {
                    name = CellTypes.Name(t),
                    text = KnowledgeText.Describe(t, book.Get(t)),
                    truth = KnowledgeText.Describe(t, truth.Get(t)),
                    same = book.Get(t).Equals(truth.Get(t)),
                }).ToArray(),
                run = RunJson(test, run),
                truthRun = RunJson(test, truthRun),
                plainRun = RunJson(test, plainRun),
                sameAsPlain = plainRun.Trail.SequenceEqual(run.Trail),
                habits = HabitJson(model.Habits),
                diag = diag == null ? null : new { lines = diag.Lines, culprits = diag.Culprits.Select(CellTypes.Name).ToArray(), multiple = diag.MultipleWrong },
                validation = new
                {
                    valid = validation.IsValid, solveTurns = validation.SolveTurns,
                    errors = validation.Errors.Select(e => new { code = e.Code.ToString(), message = e.Message, pos = e.Pos.HasValue ? Index(test, e.Pos.Value) : -1 }).ToArray(),
                },
            };
            return (json, ok, line);
        }

        /// <summary>시범 동작 실행. "R3" = 오른쪽 3번, "@x,y" = 그 칸까지 진짜 규칙의 가장 빠른 길.</summary>
        private static Demonstration Teach(GridMap user, string script)
        {
            var rec = new Recorder(user);
            foreach (var token in script.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (var d in Moves(user, rec.State, token))
                    if (rec.Apply(d) != Outcome.Moved)
                        throw new InvalidOperationException("시범 동작 '" + token + "' 에서 막히거나 죽었습니다: " + rec.State + " (사유 " + rec.FailReason + ", " + rec.TurnsUsed + "/" + StepCounter.MaxDemoTurns(user) + "턴)");
            }
            return rec.Finish();
        }

        private static IEnumerable<Dir> Moves(GridMap map, GameState from, string token)
        {
            if (token[0] == '@')
            {
                var xy = token.Substring(1).Split(',');
                var target = new Pos(int.Parse(xy[0]), int.Parse(xy[1]));
                return Planner.Find(map, from, (GameState s, Dir d, out GameState n) => TrueRules.Step(map, s, d, out n), s => s.Pos == target)
                       ?? throw new InvalidOperationException("시범 목표 " + target + " 로 갈 수 없습니다.");
            }
            var dir = token[0] switch { 'U' => Dir.Up, 'R' => Dir.Right, 'D' => Dir.Down, 'L' => Dir.Left, _ => throw new ArgumentException("시범 동작: " + token) };
            int times = token.Length > 1 ? int.Parse(token.Substring(1)) : 1;
            return Enumerable.Repeat(dir, times);
        }

        private static void RequireSameWalls(Scenario sc, GridMap user, GridMap test)
        {
            bool same = user.Width == test.Width && user.Height == test.Height && user.Start == test.Start && user.Exit == test.Exit &&
                        user.AllPositions().All(p => (user[p].Type == CellType.Wall) == (test[p].Type == CellType.Wall));
            if (!same) throw new InvalidOperationException("사용자 맵과 테스트 맵의 벽·시작·출구가 다릅니다: " + sc.Title);
            if (user.Fragments.Count != 0) throw new InvalidOperationException("사용자 맵에는 조각이 없어야 합니다: " + sc.Title);
        }

        private static object MapJson(GridMap map)
        {
            return new
            {
                rows = Enumerable.Range(0, map.Height).Select(y => string.Concat(Enumerable.Range(0, map.Width).Select(x =>
                {
                    var p = new Pos(x, y);
                    return p == map.Start ? 'S' : GridMap.Symbol(map[p]);
                }))).ToArray(),
                lit = Enumerable.Range(0, GameState.Cycle).Select(t => map.AllPositions().Where(p => map.IsLit(p, t)).Select(p => Index(map, p)).ToArray()).ToArray(),
            };
        }

        private static object RunJson(GridMap map, RunResult r)
        {
            return new
            {
                kind = r.Kind.ToString(), stuck = r.StuckReason.ToString(), message = r.Message, turns = r.Turns,
                failPos = Index(map, r.FailPos), frames = Frames(map, Replay.OfRun(map, r)),
            };
        }

        private static object[] Frames(GridMap map, IReadOnlyList<ReplayFrame> frames)
        {
            return frames.Select(f => (object)new
            {
                p = Index(map, f.State.Pos), t = f.State.T, f = f.State.Fragments, l = f.State.Levers,
                m = f.NextMove.HasValue ? (int)f.NextMove.Value : -1,
                n = f.NewlySeen.Select(q => Index(map, q)).ToArray(),
                d = f.Dead,
            }).ToArray();
        }

        // 습관 항목 이름과 값 이름 (화면용). 05-habits.md §2
        private static readonly Dictionary<HabitItem, (string name, string[] values)> HabitText = new()
        {
            [HabitItem.Turn] = ("갈림 방에서 꺾는 방향", new[] { "직진", "왼쪽", "오른쪽", "되돌아감" }),
            [HabitItem.TowardGoal] = ("출구 쪽 출구를 고름", new[] { "아니오", "예" }),
            [HabitItem.ToDeadEnd] = ("막다른 방 쪽 출구를 고름", new[] { "아니오", "예" }),
            [HabitItem.Item] = ("레버 쪽 출구를 고름", new[] { "아니오", "예" }),
            [HabitItem.DeadEndEntry] = ("옆 막다른 방에 들어감", new[] { "아니오", "예" }),
            [HabitItem.Backtrack] = ("들어온 출구로 바로 나감", new[] { "아니오", "예" }),
            [HabitItem.Zigzag] = ("방 안에서 지그재그", new[] { "아니오", "예" }),
            [HabitItem.HorizontalFirst] = ("방 안 첫 걸음이 가로", new[] { "아니오", "예" }),
            [HabitItem.WallFollow] = ("벽에 붙어 다님", new[] { "아니오", "예" }),
        };

        private static object[] HabitJson(HabitProfile h)
        {
            return Enum.GetValues<HabitItem>().Where(i => h.Total(i) > 0).Select(i => (object)new
            {
                name = HabitText[i].name,
                total = h.Total(i),
                values = Enumerable.Range(0, HabitProfile.ValueCount(i)).Select(v => new
                {
                    label = HabitText[i].values[v], count = h.Count(i, v), rare = h.IsRare(i, v),
                }).ToArray(),
            }).ToArray();
        }

        private static int Index(GridMap map, Pos p) { return p.Y * map.Width + p.X; }
    }
}
