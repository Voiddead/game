using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

namespace Chastota885
{
    /// <summary>Главное меню и панель радиожурнала поверх сцены приёмника.</summary>
    public sealed class RadioGameUI : MonoBehaviour
    {
        internal static bool NewSession;
        [SerializeField] private Texture2D menuBackground = null;
        private AudioSource speaker;
        private int volume;
        internal static float Level { get; private set; }
        private readonly float[] samples = new float[128];
        private readonly System.Collections.Generic.Dictionary<string, AudioClip> clips =
            new System.Collections.Generic.Dictionary<string, AudioClip>();
        private SignalData playing;
        private float transition = -1;
        private float scroll;
        private float elapsed;
        private Texture2D comic;
        private string comicSheet;
        private string currentPath;
        private HiddenBroadcast bonus;
        private RadioScore score;
        private int musicVolume;
        private bool collecting;
        private bool controls;
        private enum Page { Home, Confirm, Settings, Help }
        private Page page;
        private bool hints;
        private bool isMenu;
        private GameManager game;
        private GUIStyle label;
        private GUIStyle button;

        private static readonly Color Amber = new Color32(255, 190, 108, 255);
        private static readonly Color Paper = new Color32(232, 236, 220, 255);
        private static readonly Color Mint = new Color32(133, 214, 188, 255);

        /// <summary>Считывает настройки и подключает дисплей уже после загрузки состояния.</summary>
        private void Start()
        {
            isMenu = SceneManager.GetActiveScene().name == "MainMenu";
            hints = PlayerPrefs.GetInt("frequencyHints", 1) == 1;
            volume = PlayerPrefs.GetInt("radioVolume", 75);
            musicVolume = PlayerPrefs.GetInt("musicVolume", 75);
            score = new RadioScore(gameObject, isMenu);
            if (isMenu) { SaveSystem.Refresh(); return; }
            game = GameManager.Instance;
            if (game == null) return;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0;
            game.SignalFound += PlaySignal;
            game.DayChanged += BeginNight;
            if (game.Error == null) PlaySignal(game.CurrentSignal);
        }

        private void BeginNight()
        {
            transition = 0;
            speaker.Stop();
            Level = 0;
        }

        private void PlaySignal(SignalData signal)
        {
            if (transition >= 0) return;
            int dial = Mathf.RoundToInt(game.CurrentFrequency * 10);
            bonus = signal == null ? HiddenBroadcast.Find(game.State, dial) : null;
            collecting = bonus != null && !bonus.IsSpecial && !game.State.HasFlag(bonus.Flag);
            var hidden = HiddenBroadcast.Today(game.State);
            int distance = hidden == null ? 100 : Mathf.Abs(hidden.Tenths - dial);
            var special = HiddenBroadcast.SpecialToday(game.State);
            if (special != null) distance = Mathf.Min(distance, Mathf.Abs(special.Tenths - dial));
            float hiss = distance <= 4 ? .0016f + .0007f * (5 - distance) : .0016f;
            string path = signal?.audioResourcePath ?? ("Radio/" + (bonus?.Clip ?? "static"));
            if (path == "Radio/static" && currentPath == path && speaker.isPlaying && game.Ending == null)
            {
                speaker.volume = volume * hiss;
                speaker.pitch = distance <= 4 ? 1f + .09f * (5 - distance) : 1f;
                return;
            }
            speaker.pitch = path == "Radio/static" && distance <= 4 ? 1f + .09f * (5 - distance) : 1f;
            currentPath = path;
            speaker.Stop();
            playing = signal;
            elapsed = 0;
            Level = 0;
            if (game.Ending != null) return;

            if (!clips.TryGetValue(path, out AudioClip clip))
                clips[path] = clip = Resources.Load<AudioClip>(path);
            if (!clip) Debug.LogError("Нет записи " + path);
            speaker.clip = clip;
            speaker.loop = path == "Radio/static";
            speaker.volume = volume * (speaker.loop ? hiss : .01f);
            if (clip) speaker.Play();
        }

        private void ToggleControls()
        {
            controls = !controls;
            if (controls) speaker.Pause();
            else speaker.UnPause();
        }

        private void Update()
        {
            score.Mix(game, musicVolume / 100f, speaker && speaker.isPlaying && !speaker.loop, transition >= 0);
            if (isMenu)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) page = Page.Home;
                return;
            }
            if (game == null || game.Error != null) return;
            if (transition >= 0)
            {
                transition += Time.unscaledDeltaTime;
                if (transition >= 2.2f)
                {
                    transition = -1;
                    PlaySignal(game.CurrentSignal);
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (controls) ToggleControls();
                else if (game.Save()) SceneManager.LoadScene("MainMenu");
                return;
            }
            if (game.Ending != null) return;
            if (Input.GetKeyDown(KeyCode.F1)) ToggleControls();
            if (controls) return;

            float wheel = Mouse.current?.scroll.ReadValue().y ?? 0f;
            if (InputSystem.settings.scrollDeltaBehavior != InputSettings.ScrollDeltaBehavior.UniformAcrossAllPlatforms)
                wheel /= 120f;
            scroll += wheel;
            int ticks = (int)scroll;
            scroll -= ticks;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) ticks--;
            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) ticks++;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (ticks != 0) game.AdjustFrequency(ticks * (shift ? 1f : .1f));

            speaker.GetOutputData(samples, 0);
            float peak = 0;
            foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
            Level = Mathf.Max(Level * .91f, Mathf.Clamp01(peak * 3f));
            if (ticks != 0) return;
            if (playing == null)
            {
                if (bonus != null && Input.GetKeyDown(KeyCode.R)) PlaySignal(null);
                else if (bonus != null && speaker.clip && Application.isFocused)
                {
                    if (speaker.isPlaying) elapsed = speaker.time;
                    else
                    {
                        elapsed = Duration;
                        if (collecting) game.RecordBroadcast(bonus);
                        collecting = false;
                    }
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.Alpha1)) game.SelectResponse(playing.responses[0].id);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) game.SelectResponse(playing.responses[1].id);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) game.SelectResponse("silence");
            else if (Input.GetKeyDown(KeyCode.Alpha4)) game.ChooseSecret(0);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) game.ChooseSecret(1);
            else if (Input.GetKeyDown(KeyCode.Alpha6)) game.ChooseSecret(2);
            else if (Input.GetKeyDown(KeyCode.R)) PlaySignal(playing);
            else elapsed = Mathf.Min(Duration, elapsed + Time.unscaledDeltaTime);
        }

        private float Duration => speaker.clip ? speaker.clip.length : 10f;

        private void OnDestroy()
        {
            Level = 0;
            if (game == null) return;
            game.DayChanged -= BeginNight;
            game.SignalFound -= PlaySignal;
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

            }
            if (isMenu && menuBackground != null)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), menuBackground, ScaleMode.ScaleAndCrop);
            if (game != null && game.State != null && game.Error == null) DrawAtmosphere();
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width * .045f, (Screen.height - 660 * scale) / 2f, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            if (game != null && game.Ending != null)
            {
                Fill(new Rect(-2000,-2000,5000,5000),new Color32(5,12,16,252));
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1200*scale)/2f,
                    (Screen.height-660*scale)/2f,0),Quaternion.identity,new Vector3(scale,scale,1));
                DrawComic(game.Ending);
                GUI.matrix = old;
                return;
            }
            GUI.enabled = transition < 0;
            if (isMenu)
            {
                Fill(new Rect(0, 0, 540, 660), new Color32(9, 20, 27, 235));
                Fill(new Rect(0, 0, 540, 3), Amber);
                DrawMenu();
            }
            else DrawRadio();
            GUI.enabled = true;
            GUI.matrix = old;
            if (transition >= 0)
            {
                float a = Mathf.SmoothStep(0, 1, Mathf.Min(transition, 2.2f - transition) / .65f);
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, a));
                label.alignment = TextAnchor.MiddleCenter;
                label.fontSize = (int)(34 * scale);
                label.normal.textColor = new Color(.92f,.81f,.59f,Mathf.Clamp01((a-.6f)*2.5f));
                GUI.Label(new Rect(0,0,Screen.width,Screen.height), "Д Е Н Ь    " + game.State.CurrentDay, label);
                label.alignment = TextAnchor.UpperLeft;
            }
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
                if (!SaveSystem.Ready)
                {
                    Text(190, SaveSystem.LastError, 19, Amber, 94);
                    if (ActionButton(new Rect(30, 310, 480, 54), "Повторить подключение")) SaveSystem.Refresh();
                    if (ActionButton(new Rect(30, 455, 480, 54), "Выход")) Application.Quit();
                    return;
                }
                Text(187, SaveSystem.HasSave ? "MSSQL  /  Прогресс найден" : "MSSQL  /  Подключено", 20, Mint);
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
                if (ActionButton(new Rect(30, 455, 480, 54), "Управление")) page = Page.Help;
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
                if (ActionButton(new Rect(30, 375, 480, 55), "Музыка и фон   /   " + musicVolume + "%"))
                {
                    musicVolume = (musicVolume + 25) % 125;
                    PlayerPrefs.SetInt("musicVolume", musicVolume);
                    PlayerPrefs.Save();
                }
                Text(507, "В эфире возможны резкие звуки.", 16, Amber, 36);
            }
            else
            {
                Controls(197);
            }
            if (ActionButton(new Rect(30, 552, 480, 55), "Назад")) page = Page.Home;
        }

        private void Controls(float y)
        {
            Text(y, "УПРАВЛЕНИЕ", 22, Amber);
            Text(y+47, "Колесо мыши                 0,1 МГц за шаг", 19, Paper);
            Text(y+82, "Shift + колесо                1,0 МГц за шаг", 19, Paper);
            Text(y+117, "A / D или стрелки          Настройка частоты", 19, Paper);
            Text(y+152, "1 / 2 / 3 или щелчок      Выбор действия", 19, Paper);
            Text(y+187, "R — повтор     F1 — помощь     Esc — назад", 18, Mint);
            Text(y+235, "Запись закончится, но время на выбор не ограничено. Любой ответ завершает день. Клавиша 3 — промолчать.", 18, Paper, 107);
        }

        private void Meter(int index, string title, int value, Color tint)
        {
            float x = 25 + index * 159;
            label.fontSize = 15;
            label.normal.textColor = Paper;
            GUI.Label(new Rect(x, 91, 145, 26), title, label);
            label.alignment = TextAnchor.UpperRight;
            label.normal.textColor = tint;
            GUI.Label(new Rect(x, 91, 142, 26), value + "%", label);
            label.alignment = TextAnchor.UpperLeft;
            Fill(new Rect(x, 120, 142, 8), new Color32(44,55,59,255));
            Fill(new Rect(x, 120, 142 * value / 100f, 8), tint);
        }

        private void DrawRadio()
        {
            Color panel = new Color32(8, 18, 24, 230);
            Fill(new Rect(0, 0, 510, 155), panel);
            Fill(new Rect(0, 0, 510, 2), Amber);
            if (ActionButton(new Rect(391, 20, 94, 40), "Меню"))
            {
                if (game == null || game.Error != null || game.Save()) SceneManager.LoadScene("MainMenu");
                return;
            }
            if (game == null || game.Error != null)
            {
                Text(74, game == null ? "Ошибка сцены" : game.Error, 18, Amber, 80);
                return;
            }
            var st = game.State;
            int visibleDay = transition >= 0 && transition < .65f ? st.CurrentDay - 1 : st.CurrentDay;
            Text(24, $"ДЕНЬ   {visibleDay:00} / 10", 22, Paper);
            if (game.Ending == null && ActionButton(new Rect(204,20,178,40), controls ? "Вернуться" : "Управление"))
                ToggleControls();
            Meter(0, "Паранойя", st.Paranoia, new Color32(244,134,116,255));
            Meter(1, "Связь", st.Connection, Mint);
            Meter(2, "Заряд", st.Battery, Amber);
            if (game.SaveWarning != null && game.CurrentSignal == null) Text(634,game.SaveWarning,15,Amber);
            if (controls)
            {
                Fill(new Rect(0,169,510,388),panel);
                Controls(190);
                return;
            }
            DrawSecretChoices(panel);
            if (game.Ending != null) return;
            var signal = game.CurrentSignal;
            Fill(new Rect(0,169,510,signal == null ? 180 : 484),panel);
            Text(186,$"FM   {game.CurrentFrequency:0.0} МГц",27,Amber);
            label.normal.textColor = Mint;
            label.fontSize = 16;
            GUI.Label(new Rect(338,196,160,29), bonus != null ? "ВНЕ СЕТКИ" : $"Станций   {game.Total}", label);
            for (int i=0; i<=60; i++)
            {
                float h = i%10==0 ? 17 : i%5==0 ? 10 : 5;
                Fill(new Rect(30+7.5f*i,254-h,1,h),new Color32(101,123,128,255));
            }
            Fill(new Rect(30 + 450 * (game.CurrentFrequency - 87.5f) / 20.5f,230,3,28), Amber);
            if (signal == null)
            {
                if (bonus != null)
                {
                    Text(269,bonus.Title,19,Mint);
                    Text(305,"R   Повторить      /      День продолжается",17,Paper);
                    Fill(new Rect(30,338,450,3),new Color32(47,65,66,255));
                    Fill(new Rect(30,338,450*Mathf.Clamp01(elapsed/Duration),3),Amber);
                    Fill(new Rect(0,365,510,144),panel);
                    if (bonus.IsSpecial)
                    {
                        Text(380,"Особая передача",21,Amber);
                        Text(424,"Вито Скалетта  •  Вне серий. На финал не влияет.\nR — прослушать снова",17,Paper,76);
                        return;
                    }
                    int n = bonus.Count(st);
                    Text(380,$"{bonus.SeriesName}     {Mathf.Min(n,3)} / 3",21,Amber);
                    Text(424, collecting ? "Дослушайте запись до конца, чтобы сохранить её в журнале." :
                        st.HasFlag("route_" + bonus.Series) ? "Тайный финал открыт! На десятый день выберите его на сюжетной частоте." :
                        "Запись сохранена. На другой день ищите продолжение на новой волне.",17,Paper,76);
                    return;
                }
                string stations = string.Join("     ",game.GetAvailableSignals().Select(x => x.frequency.ToString("0.0")));
                Text(269,hints ? "В эфире     " + stations + "  МГц" : "Эфир свободен",19,Mint);
                Text(305,"Колесо   ±0,1 МГц       Shift + колесо   ±1,0 МГц",17,Paper);
                var hidden = HiddenBroadcast.Today(st);
                if (hidden != null && !st.HasFlag(hidden.Flag) &&
                    Mathf.Abs(hidden.Tenths - Mathf.RoundToInt(game.CurrentFrequency * 10)) <= 4)
                {
                    Fill(new Rect(0,364,510,51),panel);
                    Text(376,"Помехи меняют тон. Попробуйте малый шаг…",17,Amber);
                }
                Fill(new Rect(0,492,510,134),panel);
                Text(508,"ЖУРНАЛ   /   ЭВАКУАЦИЯ",15,Mint);
                Text(542,st.HasFlag("tower") ? "Место    Водонапорная башня" : "Место    —",18,Paper);
                Text(576,st.HasFlag("dawn") ? "Время    Рассвет десятого дня" : "Время    —",18,Paper);
                return;
            }
            Text(264,signal.title,21,Mint);
            Text(298,signal.body,17,Paper,108);
            Fill(new Rect(30,409,450,3),new Color32(47,65,66,255));
            Fill(new Rect(30,409,450*Mathf.Clamp01(elapsed/Duration),3),Mint);
            for (int i=0;i<signal.responses.Count;i++)
            {
                var response=signal.responses[i];
                float y = 422 + i * 65;
                bool affordable = st.Battery >= response.batteryCost;
                GUI.enabled = transition < 0 && affordable;
                var area = new Rect(24,y,462,60);
                bool over = area.Contains(Event.current.mousePosition) && GUI.enabled;
                Fill(area,over ? new Color32(45,76,75,255) : new Color32(22,40,44,255));
                Fill(new Rect(24,y,3,60),affordable ? Mint : Color.gray);
                Text(y+3,$"  {i+1}    {response.text}",17,affordable ? Paper : Color.gray,27);
                int link = Delta(st,response,GameParameter.Connection);
                int fear = Delta(st,response,GameParameter.Paranoia);
                Text(y+30,$"         Заряд  {-response.batteryCost:+0;-0;0}%     Связь  {link:+0;-0;0}     Паранойя  {fear:+0;-0;0}",15,
                    affordable ? (over ? Paper : Mint) : Amber,26);
                if (GUI.Button(area,GUIContent.none,GUIStyle.none))
                {
                    game.SelectResponse(response.id);
                    break;
                }
            }
            GUI.enabled = true;
            Text(617,game.SaveWarning ?? (st.CurrentDay == GameState.LastDay && game.Unlocked.Count > 0
                ? "1–3   Обычный финал      •      Тайные варианты справа"
                : "R   Повторить      •      Выбор завершает день"),16,Amber,30);
        }

        private void DrawSecretChoices(Color panel)
        {
            if (game.Unlocked.Count == 0) return;
            bool finalDay = game.State.CurrentDay == GameState.LastDay;
            bool choose = finalDay && game.CurrentSignal != null && transition < 0;
            float h = choose ? 84 : 33;
            GUI.BeginGroup(new Rect(540, 0, 575, 129 + h * game.Unlocked.Count));
            Fill(new Rect(0,0,575,129 + h * game.Unlocked.Count),panel);
            Fill(new Rect(0,0,575,3),Amber);
            Text(18,choose ? "ВЫБЕРИТЕ ТАЙНЫЙ ФИНАЛ" :
                game.Unlocked.Count == 1 ? "ОТКРЫТ ТАЙНЫЙ ФИНАЛ" : "ОТКРЫТЫ ТАЙНЫЕ ФИНАЛЫ",21,Amber);
            for (int i=0;i<game.Unlocked.Count;i++)
            {
                var end = game.Unlocked[i];
                float y = 57 + i*h;
                if (!choose)
                {
                    Text(y,"+   " + end.title,18,Mint,30);
                    continue;
                }
                var rect = new Rect(24,y,527,76);
                bool over = rect.Contains(Event.current.mousePosition);
                Fill(rect,over ? new Color32(59,79,73,255) : new Color32(26,44,47,255));
                Fill(new Rect(24,y,4,76),Amber);
                Text(y+8,$"   {i+4}     {end.secretAction}",19,Paper,31);
                Text(y+40,"          " + end.title,16,Amber,30);
                if (GUI.Button(rect,GUIContent.none,GUIStyle.none))
                {
                    game.ChooseSecret(i);
                    GUI.EndGroup();
                    return;
                }
            }
            Text(65 + h*game.Unlocked.Count,choose ?
                "Клавиши 1–3 оставляют обычную развязку. Тайный выбор не расходует заряд." :
                finalDay ? "Настройтесь на сюжетную станцию, чтобы выбрать финал." :
                "Выбор появится на сюжетной частоте десятого дня.",16,Paper,58);
            GUI.EndGroup();
        }

        private static int Delta(GameState state, ResponseData answer, GameParameter parameter)
        {
            int before = state.GetValue(parameter);
            int after = before;
            foreach (var effect in answer.effects)
                if (effect.parameter == parameter) after = Mathf.Clamp(after + effect.amount,0,100);
            return after - before;
        }

        private void DrawComic(EndingCondition end)
        {
            if (comicSheet != end.comicSheet)
            {
                comicSheet = end.comicSheet;
                comic = Resources.Load<Texture2D>("Endings/" + comicSheet);
            }
            label.alignment = TextAnchor.MiddleCenter;
            label.fontSize = 17;
            label.normal.textColor = Mint;
            string finale = end.comicSheet == "Secret" ? "ТАЙНЫЙ ФИНАЛ" : "КОНЕЦ ЭФИРА";
            GUI.Label(new Rect(0,0,1200,30), $"ДЕНЬ   {game.State.CurrentDay:00}     /     {finale}",label);
            label.fontSize = 33;
            label.normal.textColor = Amber;
            GUI.Label(new Rect(0,32,1200,56),end.title,label);
            for (int i=0;i<3;i++)
            {
                float x = 56 + 368*i;
                // В средней полосе второго листа четыре кадра. Берём последние три.
                float u = end.id == "killer" ? (i+1)/4f : i/3f;
                float width = end.id == "killer" ? .25f : 1f/3;
                float v = (2-end.comicRow)/3f + (1f/3-width)*.5f;
                if (comic) GUI.DrawTextureWithTexCoords(new Rect(x,102,352,352),comic,
                    new Rect(u+.006f,v+.006f,width-.012f,width-.012f));
                label.fontSize=18;
                label.normal.textColor=Paper;
                GUI.Label(new Rect(x,458,352,64),end.captions[i],label);
            }
            label.fontSize=16;
            label.normal.textColor=Mint;
            GUI.Label(new Rect(88,522,1024,65),game.SaveWarning ?? end.body,label);
            label.alignment=TextAnchor.UpperLeft;
            if (ActionButton(new Rect(356,602,238,51),"Начать заново")) game.StartNewGame();
            if (ActionButton(new Rect(606,602,238,51),"Главное меню") && game.Save()) SceneManager.LoadScene("MainMenu");
        }
    }
}
