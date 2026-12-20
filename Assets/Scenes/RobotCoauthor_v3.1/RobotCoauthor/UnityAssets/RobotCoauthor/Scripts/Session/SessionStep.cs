using System;
using System.Collections.Generic;

namespace RobotCoauthor
{
    public enum StepKind
    {
        Prepare,    // калибровка / подготовка робота
        Talk,       // реплика + взгляд головы, затем пауза
        RobotDraw,  // ход робота: показать пунктир, нарисовать фигуру
        ChildTurn,  // ход ребёнка: ждём кнопку педагога «Ход ребёнка завершён»
        Reward,     // AR-награда: рисунок оживает
        ChildCopy,  // робот переносит на бумагу линии, которые ребёнок нарисовал на планшете
        RobotReply  // робот отвечает своей линией (ResponseGenerator: лучи / зеркало / эхо)
    }

    [Serializable]
    public class SessionStep
    {
        public string id;
        public StepKind kind;
        public string titleKey;
        public string sayKey;         // реплика робота (ключ L10n)
        public string look;           // куда смотрит голова: child / sheet / sun / house / pen
        public string emotion = "neutral";
        public bool isBid;            // взгляд = приглашение к совместному вниманию
        public string ghost;          // пунктир-подсказка (имя фигуры)
        public string drawShape;      // что рисует робот
        public float duration = 3f;   // пауза в секундах (для RobotDraw — сколько показывать пунктир до начала)
        public string partKey;        // режим «по шаблону»: какую часть рисуем (ключ L10n, «голову»)
    }

    /// <summary>Сценарий «Солнце и дом» — те же 8 шагов, что в интерактивном прототипе для руководителя.</summary>
    public static class SunHouseScenario
    {
        public static List<SessionStep> Steps() => new List<SessionStep>
        {
            new SessionStep { id = "s1_prepare",  kind = StepKind.Prepare,   titleKey = "step1", duration = 2f },
            new SessionStep { id = "s2_greet",    kind = StepKind.Talk,      titleKey = "step2", sayKey = "say_hello",       look = "child", emotion = "happy", duration = 4f },
            new SessionStep { id = "s3_announce", kind = StepKind.Talk,      titleKey = "step3", sayKey = "say_look_sun",    look = "sheet", isBid = true, ghost = "sun", duration = 4f },
            new SessionStep { id = "s4_draw_sun", kind = StepKind.RobotDraw, titleKey = "step4", look = "pen", ghost = "sun", drawShape = "sun", duration = 0.5f },
            new SessionStep { id = "s5_handover", kind = StepKind.Talk,      titleKey = "step5", sayKey = "say_your_turn",   look = "sun", isBid = true, ghost = "rays_zone", duration = 3f },
            new SessionStep { id = "s6_child",    kind = StepKind.ChildTurn, titleKey = "step6", look = "sheet", ghost = "rays_zone" },
            new SessionStep { id = "s7_house",    kind = StepKind.RobotDraw, titleKey = "step7", sayKey = "say_great_house", look = "house", emotion = "happy", isBid = true, ghost = "house", drawShape = "house", duration = 2.5f },
            new SessionStep { id = "s8_reward",   kind = StepKind.Reward,    titleKey = "step8", sayKey = "say_together",    look = "child", emotion = "happy", duration = 6f },
        };
    }

    /// <summary>
    /// Совместное рисование по очереди: ребёнок рисует пальцем на планшете → робот переносит рисунок на бумагу →
    /// робот отвечает своей линией → снова ребёнок. AR-аватар только ведёт игру (взгляд, реплики), сам не рисует.
    /// </summary>
    public static class CoDrawScenario
    {
        public const int Rounds = 3;

        public static List<SessionStep> Steps()
        {
            var steps = new List<SessionStep>
            {
                new SessionStep { id = "c1_prepare", kind = StepKind.Prepare, titleKey = "cd_prepare", duration = 2f },
                new SessionStep { id = "c2_greet",   kind = StepKind.Talk,    titleKey = "cd_greet", sayKey = "say_hello", look = "child", emotion = "happy", duration = 4f },
                new SessionStep { id = "c3_invite",  kind = StepKind.Talk,    titleKey = "cd_invite", sayKey = "say_you_start", look = "sheet", isBid = true, duration = 3f },
            };
            for (int r = 1; r <= Rounds; r++)
            {
                steps.Add(new SessionStep { id = $"r{r}_child", kind = StepKind.ChildTurn,  titleKey = "cd_child", look = "sheet" });
                steps.Add(new SessionStep { id = $"r{r}_copy",  kind = StepKind.ChildCopy,  titleKey = "cd_copy",  sayKey = "say_i_copy", look = "pen", duration = 1f });
                steps.Add(new SessionStep { id = $"r{r}_reply", kind = StepKind.RobotReply, titleKey = "cd_reply", sayKey = "say_my_line", look = "pen", emotion = "happy", isBid = true, duration = 1.5f });
                if (r < Rounds)
                    steps.Add(new SessionStep { id = $"r{r}_handover", kind = StepKind.Talk, titleKey = "cd_handover", sayKey = "say_your_turn_free", look = "child", isBid = true, duration = 2.5f });
            }
            steps.Add(new SessionStep { id = "c9_reward", kind = StepKind.Reward, titleKey = "cd_reward", sayKey = "say_together", look = "child", emotion = "happy", duration = 6f });
            return steps;
        }
    }

    /// <summary>
    /// Рисуем по шаблону: ребёнок рисует часть картинки по пунктиру → робот переносит её на бумагу →
    /// робот дорисовывает следующую часть. 3 круга, потом награда.
    /// </summary>
    public static class TemplateScenario
    {
        public const int Rounds = 3;

        public static List<SessionStep> Steps(string theme)
        {
            if (Array.IndexOf(TemplateLibrary.Themes, theme) < 0) theme = TemplateLibrary.Themes[0];
            var steps = new List<SessionStep>
            {
                new SessionStep { id = "t1_prepare", kind = StepKind.Prepare, titleKey = "cd_prepare", duration = 2f },
                new SessionStep { id = "t2_greet",   kind = StepKind.Talk,    titleKey = "cd_greet",  sayKey = "say_tpl_hello", partKey = TemplateLibrary.ThemeKey(theme) + "_acc", look = "child", emotion = "happy", duration = 4f },
                new SessionStep { id = "t3_invite",  kind = StepKind.Talk,    titleKey = "cd_invite", sayKey = "say_tpl_invite", look = "sheet", isBid = true, duration = 3f },
            };
            for (int r = 1; r <= Rounds; r++)
            {
                int childPart = (r - 1) * 2, robotPart = childPart + 1;
                steps.Add(new SessionStep { id = $"r{r}_child", kind = StepKind.ChildTurn, titleKey = "tpl_step_child", sayKey = "say_tpl_your_turn", look = "sheet",
                                            ghost = TemplateLibrary.ShapeName(theme, childPart), partKey = TemplateLibrary.PartKey(theme, childPart) });
                steps.Add(new SessionStep { id = $"r{r}_copy",  kind = StepKind.ChildCopy, titleKey = "cd_copy", sayKey = "say_i_copy", look = "pen", duration = 1f });
                steps.Add(new SessionStep { id = $"r{r}_robot", kind = StepKind.RobotDraw, titleKey = "tpl_step_robot", sayKey = "say_tpl_my_part", look = "pen", emotion = "happy", isBid = true,
                                            drawShape = TemplateLibrary.ShapeName(theme, robotPart), // без пунктира: часть робота появляется, когда её рисует Dobot
                                            partKey = TemplateLibrary.PartKey(theme, robotPart), duration = 2f });
            }
            steps.Add(new SessionStep { id = "t9_reward", kind = StepKind.Reward, titleKey = "cd_reward", sayKey = "say_tpl_done", partKey = TemplateLibrary.ThemeKey(theme) + "_acc", look = "child", emotion = "happy", duration = 6f });
            return steps;
        }
    }
}
