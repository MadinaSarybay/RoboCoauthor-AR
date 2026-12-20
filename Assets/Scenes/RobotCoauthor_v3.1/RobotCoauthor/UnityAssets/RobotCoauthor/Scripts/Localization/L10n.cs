using System;
using System.Collections.Generic;

namespace RobotCoauthor
{
    public enum Language { KZ, RU, EN }

    /// <summary>
    /// Все тексты на трёх языках: { казахский, русский, английский }.
    /// Чтобы добавить фразу: новая строка в таблице и ключ в LocalizedText или в коде (L10n.T("ключ")).
    /// Казахские фразы стоит проверить носителю языка / педагогу.
    /// </summary>
    public static class L10n
    {
        public static Language Current { get; private set; } = Language.RU;
        public static event Action Changed;

        public static void Set(Language lang)
        {
            Current = lang;
            Changed?.Invoke();
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            return Table.TryGetValue(key, out var arr) ? arr[(int)Current] : key;
        }

        public static string F(string key, params object[] args) => string.Format(T(key), args);

        public static string LangCode => Current == Language.KZ ? "kz" : Current == Language.RU ? "ru" : "en";

        static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // ---- кнопки ----
            { "btn_place",      new[] { "Парақты орналастыру", "Разместить лист", "Place sheet" } },
            { "btn_start",      new[] { "Бастау", "Старт", "Start" } },
            { "btn_next",       new[] { "Келесі ▶", "Далее ▶", "Next ▶" } },
            { "btn_child_done", new[] { "Баланың кезегі аяқталды", "Ход ребёнка завершён", "Child's turn done" } },
            { "btn_repeat",     new[] { "Қайталау", "Повторить шаг", "Repeat step" } },
            { "btn_stop",       new[] { "ТОҚТА", "СТОП", "STOP" } },
            { "mode_mock",      new[] { "Робот: симуляция", "Робот: симуляция", "Robot: simulation" } },
            { "mode_bridge",    new[] { "Робот: Dobot", "Робот: Dobot", "Robot: Dobot" } },
            { "ph_url",         new[] { "ws://IP-ноутбука:8765", "ws://IP-ноутбука:8765", "ws://laptop-IP:8765" } },
            { "ph_participant", new[] { "Бала коды", "Код ребёнка", "Child ID" } },

            // ---- статусы ----
            { "st_connected",    new[] { "Робот қосылды", "Робот подключён", "Robot connected" } },
            { "st_disconnected", new[] { "Робот қосылмаған", "Робот не подключён", "Robot not connected" } },
            { "st_connecting",   new[] { "Қосылуда…", "Подключение…", "Connecting…" } },
            { "st_drawing",      new[] { "Робот салып жатыр", "Робот рисует", "Robot is drawing" } },
            { "st_stopped",      new[] { "ТОҚТАТЫЛДЫ", "ОСТАНОВЛЕНО", "STOPPED" } },
            { "st_idle",         new[] { "Дайын", "Готов", "Ready" } },
            { "st_finished",     new[] { "Сабақ аяқталды. Лог сақталды:", "Занятие окончено. Лог сохранён:", "Session finished. Log saved:" } },
            { "turn_robot",      new[] { "Роботтың кезегі", "Ход робота", "Robot's turn" } },
            { "turn_child",      new[] { "Баланың кезегі", "Ход ребёнка", "Child's turn" } },

            // ---- размещение листа ----
            { "place_tap1",      new[] { "Баланың жағындағы СОЛ жақ төменгі бұрышты түртіңіз", "Коснитесь ЛЕВОГО нижнего угла листа (со стороны ребёнка)", "Tap the LEFT bottom corner of the sheet (child's side)" } },
            { "place_tap2",      new[] { "Енді ОҢ жақ төменгі бұрышты түртіңіз", "Теперь ПРАВОГО нижнего угла", "Now tap the RIGHT bottom corner" } },
            { "place_too_close", new[] { "Нүктелер тым жақын, қайталаңыз", "Точки слишком близко, повторите", "Points too close, try again" } },
            { "place_done",      new[] { "Парақ орналастырылды. Өлшенген ені: {0:F0} мм", "Лист размещён. Измеренная ширина: {0:F0} мм", "Sheet placed. Measured width: {0:F0} mm" } },
            { "place_need",      new[] { "Алдымен парақты орналастырыңыз", "Сначала разместите лист", "Place the sheet first" } },
            { "btn_quit",         new[] { "Шығу", "Выйти", "Quit" } },
            { "btn_quit_confirm", new[] { "Тағы басыңыз", "Ещё раз = выход", "Tap again" } },
            { "place_center",      new[] { "Парақты ортаға қою", "Поставить лист по центру экрана", "Place sheet at screen centre" } },
            { "place_center_done", new[] { "Парақ орналастырылды (орта бойынша)", "Лист поставлен по центру экрана", "Sheet placed at screen centre" } },
            { "btn_ar_on",  new[] { "AR: қосулы", "AR: вкл", "AR: on" } },
            { "btn_ar_off", new[] { "AR: өшірулі", "AR: выкл", "AR: off" } },
            { "place_marker_hint", new[] { "Немесе камераны маркерге бағыттаңыз", "Или наведите камеру на маркер под листом", "Or point the camera at the marker below the sheet" } },
            { "place_marker_done", new[] { "Парақ маркер бойынша орналастырылды", "Лист поставлен по маркеру", "Sheet placed by the marker" } },
            { "place_miss",      new[] { "Үстел әлі табылмады: планшетті 30–50 см биіктікте баяу жылжытып, қайта түртіңіз", "Стол ещё не найден: держите планшет в 30–50 см над столом, медленно поводите и коснитесь снова", "Table not found yet: hold the tablet 30–50 cm above the table, move slowly and tap again" } },
            { "place_scan",      new[] { "Планшетті үстел үстінде баяу жылжытыңыз", "Медленно поводите планшетом над столом", "Slowly move the tablet over the table" } },

            // ---- голова ----
            { "head_looks",      new[] { "Бас қарайды: {0}", "Голова смотрит: {0}", "Head looks at: {0}" } },
            { "look_child",      new[] { "балаға", "на ребёнка", "the child" } },
            { "look_sheet",      new[] { "параққа", "на лист", "the sheet" } },
            { "look_sun",        new[] { "күнге", "на солнце", "the sun" } },
            { "look_house",      new[] { "үйге", "на домик", "the house" } },
            { "look_pen",        new[] { "қаламға", "на перо", "the pen" } },

            // ---- шаги сценария «Солнце и дом» ----
            { "step1", new[] { "1. Дайындық және калибрлеу", "1. Подготовка и калибровка", "1. Preparation and calibration" } },
            { "step2", new[] { "2. Сәлемдесу", "2. Приветствие", "2. Greeting" } },
            { "step3", new[] { "3. Робот не салатынын көрсетеді", "3. Робот показывает, что нарисует", "3. Robot shows what it will draw" } },
            { "step4", new[] { "4. Робот күн салады", "4. Робот рисует солнце", "4. Robot draws the sun" } },
            { "step5", new[] { "5. Кезекті балаға беру", "5. Передача хода ребёнку", "5. Handing the turn to the child" } },
            { "step6", new[] { "6. Баланың кезегі: сәулелер", "6. Ход ребёнка: лучи", "6. Child's turn: rays" } },
            { "step7", new[] { "7. Робот үй салады", "7. Робот рисует домик", "7. Robot draws a house" } },
            { "step8", new[] { "8. Сурет жанданады", "8. Рисунок оживает", "8. The drawing comes alive" } },

            // ---- реплики робота ----
            { "say_hello",       new[] { "Сәлем! Бірге сурет салайық.", "Привет! Давай рисовать вместе.", "Hi! Let's draw together." } },
            { "say_look_sun",    new[] { "Қара! Мен күн саламын.", "Смотри! Я нарисую солнце.", "Look! I will draw the sun." } },
            { "say_your_turn",   new[] { "Енді сен сәулелерін сал.", "Теперь ты нарисуй лучи.", "Now you draw the rays." } },
            { "say_great_house", new[] { "Керемет! Ал мен үй саламын.", "Отлично! А я нарисую домик.", "Great! And I will draw a house." } },
            { "say_together",    new[] { "Біз бірге салдық!", "Мы нарисовали вместе!", "We drew it together!" } },
            // Совместное рисование (CoDraw). Казахский текст проверить носителю.
            { "cd_prepare",  new[] { "1. Дайындық", "1. Подготовка", "1. Preparation" } },
            { "cd_greet",    new[] { "2. Сәлемдесу", "2. Приветствие", "2. Greeting" } },
            { "cd_invite",   new[] { "3. Баланы шақыру", "3. Приглашение ребёнка", "3. Inviting the child" } },
            { "cd_child",    new[] { "Баланың кезегі: планшетте салады", "Ход ребёнка: рисует на планшете", "Child's turn: drawing on the tablet" } },
            { "cd_copy",     new[] { "Робот баланың суретін қағазға көшіреді", "Робот переносит рисунок ребёнка на бумагу", "Robot copies the child's drawing to paper" } },
            { "cd_reply",    new[] { "Робот өз сызығымен жауап береді", "Робот отвечает своей линией", "Robot answers with its own line" } },
            { "cd_handover", new[] { "Кезекті балаға беру", "Передача хода ребёнку", "Handing the turn to the child" } },
            { "cd_reward",   new[] { "Сурет жанданады", "Рисунок оживает", "The drawing comes alive" } },
            { "say_you_start",      new[] { "Сен бастай ғой, мен жалғастырамын.", "Начинай ты, а я продолжу.", "You start, and I'll continue." } },
            { "say_i_copy",         new[] { "Сенің суретіңді қағазға саламын.", "Я перенесу твой рисунок на бумагу.", "I'll put your drawing on paper." } },
            { "say_my_line",        new[] { "Ал енді менің сызығым!", "А теперь моя линия!", "And now my line!" } },
            { "say_your_turn_free", new[] { "Сенің кезегің!", "Твоя очередь!", "Your turn!" } },

            // ---- игровой интерфейс v3 (экраны R0–R7). Казахский текст проверить носителю. ----
            { "g_title",          new[] { "Бірге саламыз!", "Рисуем вместе!", "Let's draw together!" } },
            { "g_subtitle",       new[] { "Робот-серіктеспен кезекпен", "По очереди с роботом-соавтором", "Taking turns with a robot buddy" } },
            { "g_card_title",     new[] { "Бала + робот", "Ребёнок + робот", "Child + robot" } },
            { "g_card_sub",       new[] { "Сен саласың, робот жалғастырады", "Ты рисуешь, робот продолжает", "You draw, the robot continues" } },
            { "g_play",           new[] { "Ойнау", "Играть", "Play" } },
            { "g_place_and_play", new[] { "Парақты тауып, ойнау", "Найти лист и играть", "Find the sheet and play" } },
            { "g_player",         new[] { "Ойыншы: {0}", "Игрок: {0}", "Player: {0}" } },
            { "g_robot_sim",      new[] { "Робот (симуляция)", "Робот (симуляция)", "Robot (simulation)" } },
            { "g_robot_dobot",    new[] { "Робот Dobot", "Робот Dobot", "Robot Dobot" } },
            { "g_round",          new[] { "{0}/{1} айналым", "Круг {0}/{1}", "Round {0}/{1}" } },
            { "g_step",           new[] { "{0}-қадам / {1}", "Шаг {0} из {1}", "Step {0} of {1}" } },
            { "g_get_ready",      new[] { "Дайындаламыз…", "Готовимся…", "Getting ready…" } },
            { "g_turn_child",     new[] { "Сенің кезегің: саусақпен сал!", "Твой ход: рисуй пальцем!", "Your turn: draw with your finger!" } },
            { "g_turn_copy",      new[] { "Робот сенің сызығыңды салады", "Робот переносит твою линию", "Robot copies your line" } },
            { "g_turn_reply",     new[] { "Роботтың кезегі", "Ход робота", "Robot's turn" } },
            { "g_turn_reward",    new[] { "Сурет жанданады!", "Рисунок оживает!", "The drawing comes alive!" } },
            { "g_turn_look",      new[] { "Роботқа қара", "Смотри на робота", "Look at the robot" } },
            { "g_banner_child",   new[] { "Сенің кезегің!", "Твоя очередь!", "Your turn!" } },
            { "g_banner_robot",   new[] { "Енді менің сызығым!", "А теперь моя линия!", "Now my line!" } },
            { "g_done",           new[] { "Дайын!", "Готово!", "Done!" } },
            { "g_next",           new[] { "Әрі қарай", "Дальше", "Next" } },
            { "g_stop",           new[] { "ТОҚТА", "СТОП", "STOP" } },
            { "g_place_title",    new[] { "Парақты табайық", "Найдём лист бумаги", "Let's find the paper" } },
            { "g_pause_title",    new[] { "Үзіліс", "Пауза", "Pause" } },
            { "g_pause_sub",      new[] { "Робот тоқтады және күтіп тұр", "Робот остановился и ждёт", "The robot stopped and is waiting" } },
            { "g_resume",         new[] { "Жалғастыру", "Продолжить", "Continue" } },
            { "g_home",           new[] { "Мәзірге", "В меню", "Menu" } },
            { "g_menu",           new[] { "Мәзір", "Меню", "Menu" } },
            { "g_finale_title",   new[] { "Біз бірге салдық!", "Мы нарисовали вместе!", "We drew it together!" } },
            { "g_finale_sub",     new[] { "Жарайсың! Сен керемет серіктессің", "Молодец! Ты отличный соавтор", "Well done! You're a great co-artist" } },
            { "g_again",          new[] { "Тағы да", "Ещё раз", "Again" } },
            { "g_therapist",      new[] { "Педагог панелі", "Панель педагога", "Therapist panel" } },
            { "g_auto_on",        new[] { "Автоөту: қосулы", "Автопереход: вкл", "Auto-advance: on" } },
            { "g_auto_off",       new[] { "Автоөту: өшірулі", "Автопереход: выкл", "Auto-advance: off" } },
            // ---- v4: два режима игры, шаблоны. Казахский проверить носителю. ----
            { "theme_dino", new[] { "Динозавр", "Динозавр", "Dinosaur" } },
            { "theme_car", new[] { "Көлік", "Машинка", "Car" } },
            { "theme_house", new[] { "Үй", "Домик", "House" } },
            { "theme_rocket", new[] { "Зымыран", "Ракета", "Rocket" } },
            { "theme_dino_acc", new[] { "динозаврды", "динозавра", "a dinosaur" } },
            { "theme_car_acc", new[] { "көлікті", "машинку", "a car" } },
            { "theme_house_acc", new[] { "үйді", "домик", "a house" } },
            { "theme_rocket_acc", new[] { "зымыранды", "ракету", "a rocket" } },
            { "tpl_dino_0", new[] { "басын", "голову", "the head" } },
            { "tpl_dino_1", new[] { "денесін", "тело", "the body" } },
            { "tpl_dino_2", new[] { "құйрығын", "хвост", "the tail" } },
            { "tpl_dino_3", new[] { "аяқтарын", "лапы", "the legs" } },
            { "tpl_dino_4", new[] { "арқасындағы тікенектерді", "шипы на спине", "the spikes" } },
            { "tpl_dino_5", new[] { "көзі мен күлкісін", "глаз и улыбку", "the eye and smile" } },
            { "tpl_car_0", new[] { "кузовын", "кузов", "the body" } },
            { "tpl_car_1", new[] { "кабинасын", "кабину", "the cabin" } },
            { "tpl_car_2", new[] { "дөңгелегін", "колесо", "a wheel" } },
            { "tpl_car_3", new[] { "екінші дөңгелегін", "второе колесо", "the second wheel" } },
            { "tpl_car_4", new[] { "терезесін", "окно", "the window" } },
            { "tpl_car_5", new[] { "шамын", "фару", "the headlight" } },
            { "tpl_house_0", new[] { "қабырғаларын", "стены", "the walls" } },
            { "tpl_house_1", new[] { "шатырын", "крышу", "the roof" } },
            { "tpl_house_2", new[] { "есігін", "дверь", "the door" } },
            { "tpl_house_3", new[] { "терезесін", "окно", "the window" } },
            { "tpl_house_4", new[] { "мұржасын", "трубу", "the chimney" } },
            { "tpl_house_5", new[] { "күнді", "солнце", "the sun" } },
            { "tpl_rocket_0", new[] { "корпусын", "корпус", "the body" } },
            { "tpl_rocket_1", new[] { "тұмсығын", "нос", "the nose" } },
            { "tpl_rocket_2", new[] { "қанаттарын", "крылья", "the wings" } },
            { "tpl_rocket_3", new[] { "иллюминаторын", "окошко", "the porthole" } },
            { "tpl_rocket_4", new[] { "отын", "огонь", "the fire" } },
            { "tpl_rocket_5", new[] { "жұлдыздарды", "звёзды", "the stars" } },
            { "tpl_step_child", new[] { "Баланың кезегі: бөлікті салады", "Ход ребёнка: рисует часть", "Child's turn: draws a part" } },
            { "tpl_step_robot", new[] { "Робот келесі бөлікті салады", "Робот рисует следующую часть", "Robot draws the next part" } },
            { "say_tpl_hello", new[] { "Сәлем! {0} бірге салайық па?", "Привет! Нарисуем {0} вместе?", "Hi! Shall we draw {0} together?" } },
            { "say_tpl_invite", new[] { "Алдымен сен, сосын мен!", "Сначала ты, потом я!", "You first, then me!" } },
            { "say_tpl_your_turn", new[] { "Сенің кезегің! Сосын мен жалғастырамын.", "Твой ход! Потом я продолжу.", "Your turn! Then I'll continue." } },
            { "say_tpl_my_part", new[] { "Ал мен {0} саламын!", "А я нарисую {0}!", "And I'll draw {0}!" } },
            { "say_tpl_done", new[] { "Ура! Біз {0} салдық!", "Ура! Мы нарисовали {0}!", "Hooray! We drew {0}!" } },
            { "g_task_draw", new[] { "Сал:", "Нарисуй:", "Draw:" } },
            { "g_task_robot", new[] { "Робот салады:", "Робот рисует:", "Robot draws:" } },
            { "g_task_free", new[] { "қалағаныңды!", "что хочешь!", "anything you like!" } },
            { "g_mode_label", new[] { "Режим: {0} · {1}", "Режим: {0} · {1}", "Mode: {0} · {1}" } },
            { "g_mode_tpl", new[] { "Үлгі бойынша", "По шаблону", "Follow the picture" } },
            { "g_mode_free", new[] { "Еркін", "Свободно", "Free" } },
            { "g_finale_tpl", new[] { "Біз {0} салдық!", "Мы нарисовали {0}!", "We drew {0}!" } },
            { "g_mode_tpl_title", new[] { "Үлгі бойынша саламыз", "Рисуем по шаблону", "Draw a picture" } },
            { "g_mode_tpl_sub", new[] { "Робот не салу керегін айтады", "Робот подскажет, что рисовать", "The robot shows what to draw" } },
            { "g_mode_free_title", new[] { "Еркін сурет", "Свободный рисунок", "Free drawing" } },
            { "g_mode_free_sub", new[] { "Сен саласың, робот жалғастырады", "Ты рисуешь, робот продолжает", "You draw, the robot continues" } },
            { "g_what", new[] { "Не саламыз?", "Что рисуем?", "What shall we draw?" } },
            { "g_you", new[] { "Сен", "Ты", "You" } },
            { "g_robot", new[] { "Робот", "Робот", "Robot" } },
        };
    }
}
