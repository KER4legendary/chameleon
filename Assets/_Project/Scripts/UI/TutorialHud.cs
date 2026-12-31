using Chameleon.Core;
using UnityEngine;

namespace Chameleon.UI
{
    internal static class TutorialHud
    {
        internal static (string Key, string Title, string Detail) Instruction(RoundView view,
            TutorialStep row = TutorialStep.None)
        {
            var lesson = view.Tutorial;
            switch (row == TutorialStep.None ? lesson.Step : row)
            {
                case TutorialStep.Move:
                    return ("WASD", "Пройдись по лагерю", view.Hunter
                        ? "Твоя цель — поймать хамелеона. Осмотрись мышью."
                        : "Собери улики против охотника. Мышь поворачивает камеру, колесо меняет масштаб.");
                case TutorialStep.Run:
                    return ("Shift", "Пробегись", view.Hunter
                        ? "Удерживай Shift на ходу. С пленником бежать не получится."
                        : "Удерживай Shift на ходу. На шагу выносливость восстанавливается.");
                case TutorialStep.Jump:
                    return ("Пробел", "Подпрыгни", "Можно прыгать с места и на бегу. Перед новым прыжком приземлись.");
                case TutorialStep.Color:
                    return ("C", "Прими цвет окружения", "Окраска не тратит запас укрытия. Нажми C ещё раз, чтобы вернуть свой цвет.");
                case TutorialStep.Shelter:
                    return ("ЛКМ", "Спрячься в укрытии", view.AimName != null
                        ? "Нажми левую кнопку мыши, пока предмет подсвечен жёлтым. Глаза закроются."
                        : $"Подойди к бочке или другому укрытию на {lesson.Reach:0.#} м. Наведи прицел на предмет.");
                case TutorialStep.Peek:
                    return ("ПКМ", "Выгляни из укрытия", "Зажми правую кнопку мыши и осмотрись. Охотник может заметить твои глаза.");
                case TutorialStep.Pose:
                    return ("Q", "Смени позу", "Нажимай Q, чтобы наклоняться влево и вправо. Следи за запасом укрытия внизу.");
                case TutorialStep.Breath:
                    return ("Ctrl", "Задержи дыхание", "Удерживай Ctrl, чтобы сохранить спокойствие. Это работает и вне укрытия.");
                case TutorialStep.Leave:
                    return ("E", "Выйди из укрытия", "Можно выйти и по ЛКМ. Неиспользованное время сохранится.");
                case TutorialStep.Fly:
                    return ("WASD", "Поймай муху",
                        $"Подойди к мухе. Здесь она вернёт весь запас укрытия. В матче одна муха даёт {lesson.FlySeconds:0.#} с.");
                case TutorialStep.Photo:
                    return ("X", "Сфотографируй охотника", view.Ready > 0
                        ? "Камера перезаряжается. Держи охотника в центре кадра и попробуй снова."
                        : "Наведи прицел на охотника у крыльца. Когда увидишь «Снимок» с очками, нажми X.");
                case TutorialStep.Clue:
                    return ("WASD", "Найди записку", "Подойди к доске. Одна из дат или номер фургона подскажет код сейфа.");
                case TutorialStep.Safe:
                    if (row == TutorialStep.None && view.Pin != null)
                        return lesson.Clue == null
                            ? ("R", "Найди код в записке", "Нажми R, чтобы закрыть замок. Ответ на вопрос у сейфа есть на доске.")
                            : ("Enter", "Введи четыре цифры", $"В записке было «{lesson.Clue}». Дату вводи без точки.");
                    return ("R", "Открой сейф", "Прочти вопрос у дверцы. Внутри лежат журнал и ключ от клетки.");
                case TutorialStep.Deposit:
                    return ("R", "Сдай улики полиции",
                        $"Отнеси улики в ящик. Для вызова наряда хватит {view.Goal} очков. В матче нужно {lesson.MatchGoal}.");
                case TutorialStep.Bait:
                    return ("R", "Выставь приманку", "Встань в круг у костра и нажми R. В матче сюда надо заманить охотника.");
                case TutorialStep.WaitForArrest:
                    return (null, "Дождись ареста", "Следи за полоской внизу. Если охотник выйдет из круга, отсчёт начнётся заново.");
                case TutorialStep.Inspect:
                    return ("ПКМ", "Осмотри укрытие", $"Подойди на {lesson.Reach:0.#} м. Наведи прицел на предмет и удерживай ПКМ до конца осмотра.");
                case TutorialStep.Catch:
                    return ("ЛКМ", "Поймай хамелеона", $"Подойди на {lesson.Reach:0.#} м. Наведи прицел на хамелеона и зажми ЛКМ до удара сачком.");
                case TutorialStep.Cage:
                    return ("F", "Отнеси пленника в клетку", "Подойди к клетке и удерживай F, пока не заполнится полоска внизу.");
                case TutorialStep.Free:
                    if (lesson.TargetInCage)
                        return ("R", "Свободная практика", "Верни мишень на карту и поймай её снова. В меню Esc можно сменить роль.");
                    return ("Esc", "Свободная практика", view.Hunter
                        ? "Мишень снова в лагере. Лови её сачком или смени роль в меню."
                        : "В доме попробуй открыть дверь (G), выдвинуть ящик (H) и включить свет (L).");
                default: return default;
            }
        }

        internal static void Draw(RoundView view, HintPainter hints, float w)
        {
            var lesson = view.Tutorial;
            if (lesson.Hidden)
            {
                hints.Draw(w * .5f, 44, "Показать обучение", "T");
                return;
            }
            float width = Mathf.Min(496, w - 604);
            float x = (w - width) * .5f;
            const float y = 22;
            using var sheet = new HintPainter.Page(new Rect(x, y, width, 125), 0, 27);
            float left = x + 32, span = width - 49;
            var (key, title, detail) = Instruction(view);
            hints.Text(new Rect(left, y + 5, span - 130, 23),
                $"ОБУЧЕНИЕ     {lesson.Completed} ИЗ {lesson.Total}", 13, HintPainter.Green);
            hints.Key(new Rect(left + span - 105, y + 7, 23, 19), "T", 12);
            hints.Text(new Rect(left + span - 74, y + 5, 74, 23), "Свернуть", 13, HintPainter.Navy);
            float inset = 0;
            if (key != null)
            {
                float keyWidth = Mathf.Max(30, hints.Width(key, 15) + 18);
                hints.Key(new Rect(left, y + 33, keyWidth, 27), key, 15);
                inset = keyWidth + 12;
            }
            hints.Text(new Rect(left + inset, y + 29, span - inset, 34), title, 21, HintPainter.Ink);
            hints.Text(new Rect(left, y + 60, span, 48), detail, 15, HintPainter.Navy);
            float segment = (span + 3) / lesson.Total;
            for (int i = 0; i < lesson.Total; i++)
                BreathStyle.Fill(new Rect(left + i * segment, y + 111, segment - 3, 6),
                    i < lesson.Completed ? HintPainter.Green : i == lesson.Completed ? BreathStyle.Orange : HintPainter.Track);
        }

        internal static void Checklist(RoundView view, HintPainter hints, float w, float h)
        {
            var lesson = view.Tutorial;
            const float width = 498, stride = 29;
            float height = 120 + view.Checklist.Count * stride;
            float x = (w - width) / 2, y = (h - height) / 2;
            BreathStyle.Fill(new Rect(0, 0, w, h), new Color(.02f, .06f, .06f, .38f));
            using var sheet = new HintPainter.Page(new Rect(x, y, width, height), 0, stride);
            float left = x + 32;
            hints.Text(new Rect(left, y + 7, 339, 32), view.Hunter ? "Обучение за охотника" :
                "Обучение за хамелеона", 23, HintPainter.Ink);
            hints.Text(new Rect(left + 350, y + 7, 93, 32), $"{lesson.Completed} из {lesson.Total}",
                17, HintPainter.Green, TextAnchor.MiddleRight);
            hints.Text(new Rect(left, y + 36, 445, 27), "Выполняй задания в любом порядке.", 15, HintPainter.Navy);
            for (int i = 0; i < view.Checklist.Count; i++)
            {
                var (step, done) = view.Checklist[i];
                var (key, title, _) = Instruction(view, step);
                float top = y + 64 + i * stride;
                bool current = step == lesson.Step && !done;
                if (current) BreathStyle.Fill(new Rect(left - 4, top - 3, 453, 28), BreathStyle.Sun);
                hints.Key(new Rect(left, top, 73, 22), key, 13);
                hints.Text(new Rect(left + 85, top - 3, 283, 28), title, 16, done ? HintPainter.Green : HintPainter.Ink);
                if (current || done)
                    hints.Text(new Rect(left + 369, top - 3, 74, 28), done ? "Готово" : "Сейчас",
                        14, done ? HintPainter.Green : HintPainter.Ink, TextAnchor.MiddleRight);
            }
            hints.Key(new Rect(left, y + height - 38, 46, 24), "Tab");
            hints.Text(new Rect(left + 58, y + height - 40, 390, 28), "Отпусти, чтобы вернуться в лагерь", 15, HintPainter.Navy);
        }

        internal static void Marker(RoundView view, float w, float h)
        {
            var p = view.Marker;
            bool offscreen = p.z <= 0 || p.x < .03f || p.x > .97f;
            bool right = p.z > 0 ? p.x > .5f : p.x <= .5f;
            float x = offscreen ? (right ? w - 37 : 37) : p.x * w;
            float top = view.Notice != null || view.Suspicious ? 235 : 180;
            float y = offscreen ? h / 2 : Mathf.Clamp((1 - p.y) * h - 36, top, h - 223);
            if (x < 290 || x > w - 300) y = Mathf.Max(y, 282);
            if (x > w - 300 && (view.Note != null || view.HasPhoto)) x = w - 316;
            float dx = Mathf.Abs(x - w / 2);
            if (dx < 38 && Mathf.Abs(y - h / 2) < 38) y = h / 2 - 46;
            if (view.Potential > 0 && dx < 128 && Mathf.Abs(y - (h / 2 - 57)) < 46)
                y = h / 2 - 105;
            if ((view.AimName != null || view.Mask != null) && dx < 200 && Mathf.Abs(y - (h / 2 + 85)) < 54)
                y = h / 2 + 30;
            var matrix = GUI.matrix;
            float angle = offscreen ? (right ? -90 : 90) : p.y > 1 ? 180 : 0;
            GUIUtility.RotateAroundPivot(angle, new Vector2(x, y));
            BreathStyle.Fill(new Rect(x - 15, y - 15, 30, 30), HintPainter.Navy, 15);
            for (int i = 0; i < 7; i++)
            {
                BreathStyle.Fill(new Rect(x - 9 + i, y - 5 + i, 5, 4), BreathStyle.Sun);
                BreathStyle.Fill(new Rect(x + 4 - i, y - 5 + i, 5, 4), BreathStyle.Sun);
            }
            GUI.matrix = matrix;
        }
    }
}
