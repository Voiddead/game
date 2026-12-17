using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chastota885
{
    /// <summary>Главное меню и панель радиожурнала поверх сцены приёмника.</summary>
    public sealed class RadioGameUI : MonoBehaviour
    {
        internal static bool NewSession;
        [SerializeField] private Texture2D menuBackground = null;
        private AudioSource speaker;
        private int volume;
        private int playbackDay;
        private bool editing, releaseFocus;
        private enum Page { Home, Confirm, Settings, Help }
        private Page page;
        private string input;
        private string inputError;
        private bool hints;
        private bool isMenu;
        private GameManager game;
        private GUIStyle label;
        private GUIStyle button;
        private GUIStyle field;
        private static readonly Color Amber = new Color32(255, 190, 108, 255);
        private static readonly Color Paper = new Color32(232, 236, 220, 255);
        private static readonly Color Mint = new Color32(133, 214, 188, 255);

        /// <summary>Считывает настройки и подключает дисплей уже после загрузки состояния.</summary>
        private void Start()
        {
            isMenu = SceneManager.GetActiveScene().name == "MainMenu";
            hints = PlayerPrefs.GetInt("frequencyHints", 1) == 1;
            volume = PlayerPrefs.GetInt("radioVolume", 75);
            if (isMenu) return;
            game = GameManager.Instance;
            if (game == null) return;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0;
            speaker.volume = volume / 100f;
            game.SignalFound += PlaySignal;
            game.FrequencyChanged += DisplayFrequency;
            DisplayFrequency(game.CurrentFrequency);
            if (game.CurrentSignal != null) PlaySignal(game.CurrentSignal);
        }

        /// <summary>Воспроизводит передачу или короткий шум между станциями.</summary>
        private void PlaySignal(SignalData signal)
        {
            speaker.Stop();
            playbackDay = game.State.CurrentDay;
            speaker.clip = Resources.Load<AudioClip>(signal?.audioResourcePath ?? "Radio/static");
            if (speaker.clip != null) speaker.Play();
        }

        /// <summary>Управление с клавиатуры. Цифры в поле частоты не выбирают ответы.</summary>
        private void Update()
        {
            if (isMenu || game == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                game.Save();
                SceneManager.LoadScene("MainMenu");
                return;
            }
            if (game.Error != null) return;
            if (game.Ending != null || playbackDay != game.State.CurrentDay)
            {
                if (speaker.isPlaying) speaker.Stop();
                if (game.Ending != null) return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                TuneRadio();
                return;
            }
            if (editing) return;
            float step = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 1f : .1f;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) game.AdjustFrequency(-step);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) game.AdjustFrequency(step);
            else if (Input.GetKeyDown(KeyCode.Space)) { inputError = null; game.SkipDay(); }
            else if (Input.GetKeyDown(KeyCode.Alpha1) && game.CurrentResponses.Count > 0) game.SelectResponse(game.CurrentResponses[0].id);
            else if (Input.GetKeyDown(KeyCode.Alpha2) && game.CurrentResponses.Count > 1) game.SelectResponse(game.CurrentResponses[1].id);
        }

        /// <summary>Снимает подписку при смене сцены.</summary>
        private void OnDestroy()
        {
            if (game == null) return;
            game.FrequencyChanged -= DisplayFrequency;
            game.SignalFound -= PlaySignal;
        }

        /// <summary>Синхронизирует поле с ручкой приёмника.</summary>
        /// <param name="value">Частота в мегагерцах.</param>
        private void DisplayFrequency(float value)
        {
            if (speaker != null) speaker.Stop();
            releaseFocus = true;
            input = value.ToString("0.00", CultureInfo.InvariantCulture);
            inputError = null;
        }

        /// <summary>Сохраняет настройку при закрытии приложения.</summary>
        private void OnApplicationQuit()
        {
            if (game != null) game.Save();
        }

        /// <summary>Рисует подложку прямоугольной области.</summary>
        /// <param name="rect">Область экрана.</param>
        /// <param name="color">Цвет подложки.</param>
        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        /// <summary>Размещает надпись на панели.</summary>
        /// <param name="y">Высота от верхнего края.</param>
        /// <param name="text">Содержимое.</param>
        /// <param name="size">Кегль.</param>
        /// <param name="color">Цвет текста.</param>
        /// <param name="height">Высота блока.</param>
        private void Text(float y, string text, int size, Color color, float height = 48)
        {
            label.fontSize = size;
            label.normal.textColor = color;
            GUI.Label(new Rect(30, y, 480, height), text, label);
        }

        /// <summary>Создаёт кнопку с подсветкой при наведении.</summary>
        /// <param name="rect">Область кнопки.</param>
        /// <param name="text">Подпись команды.</param>
        private bool ActionButton(Rect rect, string text)
        {
            bool over = rect.Contains(Event.current.mousePosition) && GUI.enabled;
            Fill(rect, over ? new Color32(62, 89, 84, 255) : new Color32(32, 54, 57, 255));
            Fill(new Rect(rect.x, rect.y, 3, rect.height), over ? Amber : Mint);
            return GUI.Button(rect, text, button);
        }

        /// <summary>Масштабирует интерфейс под размер окна.</summary>
        private void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                button = new GUIStyle(GUIStyle.none) {
                    font = GUI.skin.label.font, fontSize = 19, wordWrap = true,
                    padding = new RectOffset(14, 14, 2, 2), alignment = TextAnchor.MiddleLeft
                };
                button.normal.textColor = Paper;
                button.hover.textColor = Amber;
                button.active.textColor = Mint;
                field = new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            }
            if (isMenu && menuBackground != null)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), menuBackground, ScaleMode.ScaleAndCrop);
            if (game != null && game.State != null && game.Error == null) DrawAtmosphere();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * .045f, (Screen.height - 660 * scale) / 2f, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            Fill(new Rect(0, 0, 540, 660), new Color32(9, 20, 27, 245));
            Fill(new Rect(0, 0, 540, 3), Amber);
            if (isMenu) DrawMenu();
            else DrawRadio();
            GUI.matrix = old;
        }

        /// <summary>Затемняет дом при разряде и показывает обрывки голосов за пределами журнала.</summary>
        private void DrawAtmosphere()
        {
            if (game.Ending?.id == "blackout")
            {
                Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
                return;
            }
            if (game.State.Paranoia < 70 || (game.Ending != null && game.Ending.id != "echo")) return;
            float time = Time.unscaledTime;
            float intensity = (game.State.Paranoia - 60) / 40f;
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.06f, .01f, .02f, .45f * intensity));
            label.fontSize = Mathf.Max(14, Screen.height / 32);
            label.normal.textColor = new Color(.96f, .87f, .74f, intensity * (.5f + .38f * Mathf.Sin(time * 1.5f)));
            int phase = (int)(time / 4.2f) % 3;
            string words = phase == 0 ? "я слышу тебя" : phase == 1 ? "обернись" : "ты забыл выключить меня";
            GUI.Label(new Rect(Screen.width * (.58f + .04f * Mathf.Sin(time * .6f)),
                Screen.height * (.18f + .26f * phase), Screen.width * .38f, Screen.height * .2f), words, label);
        }

        /// <summary>Открывает игровую сцену с выбранным режимом запуска.</summary>
        /// <param name="fresh">Начать прохождение заново.</param>
        private static void Play(bool fresh)
        {
            NewSession = fresh;
            SceneManager.LoadScene("MainScene");
        }

        /// <summary>Показывает команды запуска, подтверждение, настройки и правила игры.</summary>
        private void DrawMenu()
        {
            Text(44, "Ч А С Т О Т А", 24, Mint);
            Text(82, "88.5", 72, Amber, 100);
            if (page == Page.Home)
            {
                Text(187, "Сигнал где-то рядом…", 22, Paper);
                bool hasSave = SaveSystem.HasSave;
                GUI.enabled = hasSave;
                if (ActionButton(new Rect(30, 260, 480, 54), "Продолжить")) Play(false);
                GUI.enabled = true;
                if (ActionButton(new Rect(30, 325, 480, 54), "Новая игра"))
                {
                    if (hasSave) page = Page.Confirm;
                    else Play(true);
                }
                if (ActionButton(new Rect(30, 390, 480, 54), "Настройки")) page = Page.Settings;
                if (ActionButton(new Rect(30, 455, 480, 54), "Как играть")) page = Page.Help;
                if (ActionButton(new Rect(30, 520, 480, 54), "Выход")) Application.Quit();
                return;
            }
            if (page == Page.Confirm)
            {
                Text(220, "Начать новую историю? Текущее прохождение будет заменено.", 23, Paper, 110);
                if (ActionButton(new Rect(30, 380, 480, 60), "Начать заново")) Play(true);
            }
            else if (page == Page.Settings)
            {
                Text(215, "Настройки приёмника", 25, Mint);
                if (ActionButton(new Rect(30, 280, 480, 60), "Подсказки частот   /   " + (hints ? "Вкл." : "Выкл.")))
                {
                    hints = !hints;
                    PlayerPrefs.SetInt("frequencyHints", hints ? 1 : 0);
                    PlayerPrefs.Save();
                }
                if (ActionButton(new Rect(30, 445, 480, 55), "Громкость радио   /   " + volume + "%"))
                {
                    volume = (volume + 25) % 125;
                    PlayerPrefs.SetInt("radioVolume", volume);
                    PlayerPrefs.Save();
                }
                Text(364, "Подсказки показывают доступные частоты в журнале. Без них ищите передачи вручную.", 19, Paper, 116);
            }
            else
            {
                Text(202, "Десять дней в заброшенном доме", 23, Mint);
                Text(251, "Ищите передачи, отмечайте улики и следите за зарядом. Любое действие под сообщением завершает день. Можно просто пропустить день.", 19, Paper, 125);
                Text(382, "A / D или стрелки — настройка, Shift — крупный шаг. Enter — поиск и повтор. 1 / 2 — выбор. Пробел — пропуск. Esc — меню.", 18, Amber, 133);
            }
            if (ActionButton(new Rect(30, 537, 480, 55), "Назад")) page = Page.Home;
        }

        /// <summary>Обрабатывает ввод с десятичной точкой или запятой.</summary>
        private void TuneRadio()
        {
            if (!float.TryParse(input.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out float value) || value < 87.5f || value > 108f || float.IsNaN(value))
            {
                inputError = "Введите частоту от 87,5 до 108 МГц.";
                return;
            }
            game.TuneFrequency(value);
        }

        /// <summary>Выводит фактическое состояние игры, включая восстановленный финал.</summary>
        private void DrawRadio()
        {
            if (ActionButton(new Rect(376, 23, 134, 40), "В меню"))
            {
                if (game != null) game.Save();
                SceneManager.LoadScene("MainMenu");
                return;
            }
            if (game == null || game.Error != null)
            {
                Text(110, game == null ? "Игровая сцена не загружена." : game.Error, 21, Amber, 150);
                return;
            }
            var state = game.State;
            Text(25, "ДЕНЬ  " + state.CurrentDay + "  /  " + GameManager.LastDay, 23, Mint);
            Text(79, $"Связь {state.Connection}     Паранойя {state.Paranoia}     Заряд {state.Battery}%", 19, Paper);
            if (game.Ending != null && game.SaveWarning != null) Text(602, game.SaveWarning, 17, Amber);
            if (game.Ending != null)
            {
                Text(161, game.Ending.title, 30, Amber, 84);
                Text(248, game.Ending.body, 23, Paper, 216);
                if (ActionButton(new Rect(30, 500, 480, 58), "Начать заново")) game.StartNewGame();
                return;
            }
            if (ActionButton(new Rect(30, 130, 75, 50), "−0,1")) game.AdjustFrequency(-.1f);
            if (releaseFocus)
            {
                GUI.FocusControl(null);
                releaseFocus = false;
            }
            GUI.SetNextControlName("frequency");
            input = GUI.TextField(new Rect(115, 130, 136, 50), input ?? "", 7, field);
            editing = GUI.GetNameOfFocusedControl() == "frequency";
            if (ActionButton(new Rect(261, 130, 77, 50), "+0,1")) game.AdjustFrequency(.1f);
            if (ActionButton(new Rect(350, 130, 160, 50), "Поиск")) TuneRadio();
            string status = game.SaveWarning ?? inputError ?? game.Status;
            if (game.CurrentSignal != null && game.SaveWarning == null && inputError == null &&
                !game.CurrentSignal.responses.Exists(r => r.batteryCost <= state.Battery))
                status = "Заряда мало. Можно пропустить день.";
            Text(195, status, 18, Amber, 50);
            float x = 30;
            if (hints)
            {
                foreach (var station in game.GetAvailableSignals())
                {
                    if (ActionButton(new Rect(x, 245, 145, 41), station.frequency.ToString("0.0") + " МГц"))
                        game.TuneFrequency(station.frequency);
                    x += 155;
                }
            }
            if (ActionButton(new Rect(30, 600, 480, 43), "Пропустить день    /    Пробел"))
            {
                game.SkipDay();
                inputError = null;
                return;
            }
            var signal = game.CurrentSignal;
            if (signal == null)
            {
                Text(312, "Журнал эфира", 27, Mint);
                Text(365, state.HasFlag("tower") ? "Место сбора — водонапорная башня" : "Место сбора неизвестно", 20, Paper);
                Text(407, state.HasFlag("dawn") ? "Отправление — рассвет десятого дня" : "Время отправления неизвестно", 20, Paper);
                Text(470, "A / D — настройка, Shift — шаг 1 МГц. Enter — поиск. Выбор завершает день. Пропуск не тратит заряд.", 18, Amber, 110);
                return;
            }
            Text(300, signal.title, 24, Mint);
            Text(340, signal.body, 18, Paper, 126);
            for (int i = 0; i < signal.responses.Count; i++)
            {
                var response = signal.responses[i];
                GUI.enabled = state.Battery >= response.batteryCost;
                bool selected = ActionButton(new Rect(30, 468 + 66 * i, 480, 60),
                    (i + 1) + ". " + response.text + (response.batteryCost > 0 ? "   −" + response.batteryCost + "%" : ""));
                GUI.enabled = true;
                if (selected)
                {
                    game.SelectResponse(response.id);
                    break;
                }
            }
        }
    }
}
