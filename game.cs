using System;
using System.Drawing;
using System.Windows.Forms;
using System.Media;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;

public class GameForm : Form {
    [DllImport("winmm.dll")]
    private static extern int waveOutSetVolume(IntPtr hwo, uint dwVolume);

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    public static extern uint timeBeginPeriod(uint uMilliseconds);

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeMessage {
        public IntPtr hWnd; public uint msg; public IntPtr wParam;
        public IntPtr lParam; public uint time; public Point p;
    }

    [DllImport("user32.dll")]
    public static extern bool PeekMessage(out NativeMessage lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    private int currentScreen = 0;
    private int hoveredButton = 0;
    private int hoveredSettingRow = -1;
    private int hoveredArrow = 0; 
    
    private System.Windows.Forms.Timer loadingTimer;
    private Stopwatch frameTimer = Stopwatch.StartNew();
    private int loadingProgress = 0;
    private SoundPlayer bgMusic;

    private int fpsCount = 0;
    private int currentFps = 0;
    private Stopwatch fpsCounterTimer = Stopwatch.StartNew();

    // ДОБАВЛЕНО: Новый массив опций для показа FPS
    private string[][] settingOptions = new string[][] {
        new string[] { "0%", "10%", "20%", "30%", "40%", "50%", "60%", "70%", "80%", "90%", "100%" }, // Громкость
        new string[] { "Низкое", "Среднее", "Ультра" },                                              // Текстуры 
        new string[] { "30 FPS", "60 FPS", "Без ограничений" },                                      // FPS
        new string[] { "Выкл", "Вкл (Anti-Aliasing)" },                                              // Сглаживание
        new string[] { "Выкл", "Вкл" }                                                               // ПОКАЗ FPS
    };
    
    // ДОБАВЛЕНО: Название новой настройки
    private string[] settingNames = {
        "ГРОМКОСТЬ ЗВУКА И МУЗЫКИ",
        "КАЧЕСТВО ТЕКСТУР",
        "ОГРАНИЧЕНИЕ КАДРОВ (FPS)",
        "СГЛАЖИВАНИЕ (ANTI-ALIASING)",
        "ПОКАЗ СЧЕТЧИКА FPS"
    };

    // ДОБАВЛЕНО: Дефолтное значение для показа FPS (1 = Вкл)
    private int[] settingSelections = new int[] { 7, 2, 1, 0, 1 }; 

    private int playerHP = 3;
    private int dealerHP = 3;
    private int[] shotgun = new int[8];
    private int totalShells = 0;
    private int currentShellIndex = 0;
    private int liveCount = 0;
    private int blankCount = 0;
    private string gameLog = ""; 
    private Random rnd = new Random();

    public GameForm() {
        try { timeBeginPeriod(1); } catch {} 

        this.Text = "Game of Luck";
        this.BackColor = Color.Black;
        this.FormBorderStyle = FormBorderStyle.None;
        this.WindowState = FormWindowState.Maximized;
        this.Bounds = Screen.PrimaryScreen.Bounds;
        this.DoubleBuffered = true; 

        LoadSettings();

        try {
            Stream audioStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("lobby.wav");
            if (audioStream != null) {
                bgMusic = new SoundPlayer(audioStream);
                bgMusic.PlayLooping(); 
            }
        } catch {}
        
        ApplyVolume(); 

        loadingTimer = new System.Windows.Forms.Timer();
        loadingTimer.Interval = 20;
        loadingTimer.Tick += (sender, e) => {
            loadingProgress += 2;
            if (loadingProgress >= 100) {
                loadingTimer.Stop();
                currentScreen = 3; 
                GenerateShells();  
            }
            this.Invalidate();
        };

        Application.Idle += GameLoop;

        this.Paint += (sender, e) => {
            Graphics g = e.Graphics;
            
            if (settingSelections[3] == 1) {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            } else {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
            }

            int cX = this.Width / 2;
            int cY = this.Height / 2;
            int btnWidth = 300;

            Font titleFont = new Font("Courier New", 45, FontStyle.Bold);
            Font btnFont = new Font("Courier New", 20, FontStyle.Bold);
            Font uiFont = new Font("Courier New", 18, FontStyle.Bold);
            Font logFont = new Font("Courier New", 14, FontStyle.Regular);
            Font setListFont = new Font("Courier New", 14, FontStyle.Bold);

            // ИЗМЕНЕНО: Отрисовка счетчика кадров теперь зависит от настройки
            if (settingSelections[4] == 1) {
                g.DrawString("FPS: " + currentFps, uiFont, Brushes.Green, 20, 20);
            }

            StringFormat centerFormat = new StringFormat();
            centerFormat.Alignment = StringAlignment.Center;

            if (currentScreen == 0) {
                int startX = cX - (btnWidth / 2);
                int startY = cY - 100;

                g.DrawString("ИГРА НА УДАЧУ", titleFont, Brushes.DarkRed, cX, startY - 120, centerFormat);

                string[] menuItems = { "Начать игру", "Настройки", "Информация", "Выход" };
                for (int i = 0; i < menuItems.Length; i++) {
                    int yPos = startY + (i * 60);
                    Color btnColor = (hoveredButton == (i + 1)) ? Color.White : Color.FromArgb(60, 60, 60);
                    g.DrawRectangle(new Pen(btnColor, 2), startX, yPos, btnWidth, 45);
                    g.DrawString(menuItems[i], btnFont, new SolidBrush(btnColor), startX + (btnWidth/2) - (int)g.MeasureString(menuItems[i], btnFont).Width/2, yPos + 8);
                }
            } 
            else if (currentScreen == 4) {
                g.DrawString("НАСТРОЙКИ", titleFont, Brushes.DarkRed, cX, 60, centerFormat);
                
                int startY = cY - 120;
                int rowHeight = 60;

                for (int i = 0; i < settingNames.Length; i++) {
                    int yPos = startY + (i * rowHeight);
                    bool isHovered = (hoveredSettingRow == i);
                    Color nameColor = isHovered ? Color.White : Color.FromArgb(150, 150, 150);

                    g.DrawString(settingNames[i] + ":", setListFont, new SolidBrush(nameColor), cX - 350, yPos);

                    string valText = settingOptions[i][settingSelections[i]];
                    Color leftArrowColor = (isHovered && hoveredArrow == 1) ? Color.Red : Color.FromArgb(80, 80, 80);
                    Color rightArrowColor = (isHovered && hoveredArrow == 2) ? Color.Red : Color.FromArgb(80, 80, 80);
                    Color valColor = isHovered ? Color.White : Color.Gray;

                    g.DrawString("<", setListFont, new SolidBrush(leftArrowColor), cX + 150, yPos);
                    g.DrawString(valText, setListFont, new SolidBrush(valColor), cX + 230, yPos, new StringFormat { Alignment = StringAlignment.Center });
                    g.DrawString(">", setListFont, new SolidBrush(rightArrowColor), cX + 290, yPos);
                }

                g.DrawString("Ядро бинарного звука: СТАБИЛЬНО", logFont, Brushes.DarkRed, cX, startY + (settingNames.Length * rowHeight) + 20, centerFormat);

                int backY = this.Height - 100;
                Color backColor = (hoveredButton == 9) ? Color.White : Color.FromArgb(60, 60, 60);
                g.DrawRectangle(new Pen(backColor, 2), cX - 150, backY, 300, 45);
                g.DrawString("Назад в меню", btnFont, new SolidBrush(backColor), cX - (int)g.MeasureString("Назад в меню", btnFont).Width/2, backY + 8);
            }
            else if (currentScreen == 1) {
                g.DrawString("ИНФОРМАЦИЯ", titleFont, Brushes.DarkRed, cX, cY - 250, centerFormat);
                
                string infoText = "Создатели: Prototype & Google Gemini\n" +
                                  "Версия игры: v0.0 Pre-Alpha\n\n" +
                                  "Информация о игре: Игра создана на бинарном коде.\n" +
                                  "Моя игра похожа на игру BUCKSHOT ROULETTE от MIKE KLUBNIKA.\n" +
                                  "Пожалуйста не путайте меня Prototype & Google Gemini и MIKE KLUBNIKA.\n" +
                                  "Мы все разные разработчики.\n\n" +
                                  "Так же я веду свой канал на Ютубе.\n" +
                                  "Название канала: He who watches from the darkness - из темноты\n" +
                                  "Ссылка на мой канал: https://youtube.com/@observer_from_the_darkness\n" +
                                  "Ссылка на мой тг канал: https://t.me/watchesfromdarkness";
                
                g.DrawString(infoText, logFont, Brushes.Gray, cX - 420, cY - 120);

                Color backColor = (hoveredButton == 5) ? Color.White : Color.FromArgb(60, 60, 60);
                g.DrawRectangle(new Pen(backColor, 2), cX - 150, this.Height - 100, 300, 45);
                g.DrawString("Назад в меню", btnFont, new SolidBrush(backColor), cX - (int)g.MeasureString("Назад в меню", btnFont).Width/2, this.Height - 92);
            }
            else if (currentScreen == 2) {
                int startX = cX - (btnWidth / 2);
                g.DrawString("ПОДГОТОВКА СТВОЛА...", btnFont, Brushes.DarkRed, cX, cY - 30, centerFormat);
                g.DrawRectangle(new Pen(Color.FromArgb(40, 40, 40), 2), startX, cY + 30, btnWidth, 20);
                g.FillRectangle(Brushes.DarkRed, startX + 2, cY + 32, (btnWidth * loadingProgress) / 100 - 3, 17);
            }
            else if (currentScreen == 3) {
                Pen tablePen = new Pen(Color.FromArgb(40, 40, 40), 5);
                g.DrawRectangle(tablePen, 50, 50, this.Width - 100, this.Height - 100);

                g.DrawString("ВЫ: " + GetHpStars(playerHP), uiFont, Brushes.White, 80, 80);
                g.DrawString("ДИЛЕР: " + GetHpStars(dealerHP), uiFont, Brushes.DarkRed, this.Width - 350, 80);

                g.DrawString(gameLog, logFont, Brushes.Gray, 80, cY - 120);

                int gameBtnWidth = 280;
                int btnY = cY + 40;

                Color selfColor = (hoveredButton == 7) ? Color.White : Color.FromArgb(60, 60, 60);
                g.DrawRectangle(new Pen(selfColor, 2), cX - 300, btnY, gameBtnWidth, 50);
                g.DrawString("Стрелять в себя", btnFont, new SolidBrush(selfColor), cX - 300 + (gameBtnWidth/2) - (int)g.MeasureString("Стрелять в себя", btnFont).Width/2, btnY + 10);

                Color dealerColor = (hoveredButton == 8) ? Color.White : Color.FromArgb(60, 60, 60);
                g.DrawRectangle(new Pen(dealerColor, 2), cX + 20, btnY, gameBtnWidth, 50);
                g.DrawString("Стрелять в Дилера", btnFont, new SolidBrush(dealerColor), cX + 20 + (gameBtnWidth/2) - (int)g.MeasureString("Стрелять в Дилера", btnFont).Width/2, btnY + 10);

                Color exitColor = (hoveredButton == 6) ? Color.White : Color.FromArgb(40, 40, 40);
                g.DrawRectangle(new Pen(exitColor, 2), cX - (btnWidth / 2), this.Height - 120, btnWidth, 45);
                g.DrawString("Сбежать в меню", btnFont, new SolidBrush(exitColor), cX - (int)g.MeasureString("Сбежать в меню", btnFont).Width/2, this.Height - 112);
            }
        };

        this.MouseMove += (sender, e) => {
            hoveredButton = 0;
            hoveredSettingRow = -1;
            hoveredArrow = 0;
            int cX = this.Width / 2;
            int cY = this.Height / 2;
            int btnWidth = 300;

            if (currentScreen == 0) {
                int startX = cX - (btnWidth / 2);
                int startY = cY - 100;
                for (int i = 0; i < 4; i++) {
                    int yPos = startY + (i * 60);
                    if (e.X >= startX && e.X <= startX + btnWidth && e.Y >= yPos && e.Y <= yPos + 45) hoveredButton = i + 1;
                }
            } 
            else if (currentScreen == 1) {
                if (e.X >= cX - 150 && e.X <= cX + 150 && e.Y >= this.Height - 100 && e.Y <= this.Height - 55) hoveredButton = 5;
            }
            else if (currentScreen == 4) {
                int startY = cY - 120;
                int rowHeight = 60;
                
                for (int i = 0; i < settingNames.Length; i++) {
                    int yPos = startY + (i * rowHeight);
                    if (e.X >= cX - 360 && e.X <= cX + 320 && e.Y >= yPos && e.Y <= yPos + 30) {
                        hoveredSettingRow = i;
                        if (e.X >= cX + 130 && e.X <= cX + 180) hoveredArrow = 1;      
                        else if (e.X >= cX + 270 && e.X <= cX + 320) hoveredArrow = 2; 
                    }
                }
                
                int backY = this.Height - 100;
                if (e.X >= cX - 150 && e.X <= cX + 150 && e.Y >= backY && e.Y <= backY + 45) hoveredButton = 9;
            }
            else if (currentScreen == 3) {
                int btnY = cY + 40;
                if (e.X >= cX - 150 && e.X <= cX + 150 && e.Y >= this.Height - 120 && e.Y <= this.Height - 75) hoveredButton = 6;
                if (e.X >= cX - 300 && e.X <= cX - 20 && e.Y >= btnY && e.Y <= btnY + 50) hoveredButton = 7;
                if (e.X >= cX + 20 && e.X <= cX + 300 && e.Y >= btnY && e.Y <= btnY + 50) hoveredButton = 8;
            }
        };

        this.MouseClick += (sender, e) => {
            if (currentScreen == 0) {
                if (hoveredButton == 1) {
                    playerHP = 3; dealerHP = 3;
                    loadingProgress = 0; currentScreen = 2; hoveredButton = 0;
                    loadingTimer.Start();
                }
                else if (hoveredButton == 2) { currentScreen = 4; hoveredButton = 0; }
                else if (hoveredButton == 3) { currentScreen = 1; hoveredButton = 0; }
                else if (hoveredButton == 4) { Application.Exit(); }
            } 
            else if (currentScreen == 1) {
                if (hoveredButton == 5) { currentScreen = 0; hoveredButton = 0; }
            }
            else if (currentScreen == 4) {
                if (hoveredButton == 9) { currentScreen = 0; hoveredButton = 0; }
                
                if (hoveredSettingRow != -1 && hoveredArrow != 0) {
                    if (hoveredArrow == 1) { 
                        settingSelections[hoveredSettingRow]--;
                        if (settingSelections[hoveredSettingRow] < 0) 
                            settingSelections[hoveredSettingRow] = settingOptions[hoveredSettingRow].Length - 1;
                    } 
                    else if (hoveredArrow == 2) { 
                        settingSelections[hoveredSettingRow]++;
                        if (settingSelections[hoveredSettingRow] >= settingOptions[hoveredSettingRow].Length) 
                            settingSelections[hoveredSettingRow] = 0;
                    }

                    if (hoveredSettingRow == 0) ApplyVolume();     

                    SaveSettings();
                }
            }
            else if (currentScreen == 3) {
                if (hoveredButton == 6) { currentScreen = 0; hoveredButton = 0; } 
                else if (hoveredButton == 7) { Shoot(true); }  
                else if (hoveredButton == 8) { Shoot(false); } 
            }
        };

        this.KeyDown += (sender, e) => {
            if (e.KeyCode == Keys.Escape) Application.Exit();
        };
    }

    private void SaveSettings() {
        try {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\GameOfLuck")) {
                if (key != null) {
                    key.SetValue("Volume", settingSelections[0]);
                    key.SetValue("Textures", settingSelections[1]);
                    key.SetValue("FPS", settingSelections[2]);
                    key.SetValue("AntiAliasing", settingSelections[3]);
                    // ДОБАВЛЕНО: Сохраняем настройку счетчика
                    key.SetValue("ShowFPS", settingSelections[4]);
                }
            }
        } catch { } 
    }

    private void LoadSettings() {
        try {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\GameOfLuck")) {
                if (key != null) {
                    settingSelections[0] = (int)key.GetValue("Volume", 7);
                    settingSelections[1] = (int)key.GetValue("Textures", 2);
                    settingSelections[2] = (int)key.GetValue("FPS", 1);
                    settingSelections[3] = (int)key.GetValue("AntiAliasing", 0);
                    // ДОБАВЛЕНО: Загружаем настройку счетчика (1 по умолчанию)
                    settingSelections[4] = (int)key.GetValue("ShowFPS", 1);
                }
            }
        } catch { }
    }

    private bool IsApplicationIdle() {
        NativeMessage result;
        return !PeekMessage(out result, IntPtr.Zero, 0, 0, 0); 
    }

    private void GameLoop(object sender, EventArgs e) {
        while (IsApplicationIdle()) {
            double targetMs = 0; 
            if (settingSelections[2] == 0) targetMs = 1000.0 / 30.0;     
            else if (settingSelections[2] == 1) targetMs = 1000.0 / 60.0; 

            if (frameTimer.Elapsed.TotalMilliseconds >= targetMs) {
                fpsCount++;
                if (fpsCounterTimer.ElapsedMilliseconds >= 1000) {
                    currentFps = fpsCount;
                    fpsCount = 0;
                    fpsCounterTimer.Restart();
                }

                this.Refresh(); 
                frameTimer.Restart();
            } else {
                Thread.Sleep(1); 
            }
        }
    }

    private void ApplyVolume() {
        ushort volLevel = (ushort)((0xFFFF / 10) * settingSelections[0]);
        uint v = ((uint)volLevel & 0xffff) | ((uint)volLevel << 16);
        waveOutSetVolume(IntPtr.Zero, v);
    }

    private void GenerateShells() {
        totalShells = rnd.Next(2, 6); 
        liveCount = rnd.Next(1, totalShells); 
        blankCount = totalShells - liveCount;
        if (blankCount == 0) { blankCount = 1; totalShells++; }

        for (int i = 0; i < totalShells; i++) {
            if (i < liveCount) shotgun[i] = 1; else shotgun[i] = 0;
        }

        for (int i = totalShells - 1; i > 0; i--) {
            int j = rnd.Next(i + 1);
            int temp = shotgun[i];
            shotgun[i] = shotgun[j];
            shotgun[j] = temp;
        }

        currentShellIndex = 0;
        gameLog = "Новый раунд! Дробовик заряжен.\nРасклад на столе: Боевых [" + liveCount + "] | Холостых [" + blankCount + "].\nВаш ход.";
    }

    private void Shoot(bool targetSelf) {
        if (playerHP <= 0 || dealerHP <= 0) return;
        int currentShell = shotgun[currentShellIndex];
        currentShellIndex++;

        if (targetSelf) {
            if (currentShell == 1) { playerHP--; liveCount--; gameLog = "БАБАХ! Вы выстрелили в себя БОЕВЫМ патроном!\n"; } 
            else { blankCount--; gameLog = "*КЛИК*... Холостой! Вам повезло, ход остается у вас.\n"; CheckRoundEnd(); return; }
        } else {
            if (currentShell == 1) { dealerHP--; liveCount--; gameLog = "БАБАХ! Настоящий патрон летит прямо в Дилера!\n"; } 
            else { blankCount--; gameLog = "*КЛИК*... Дробовик щелкнул. Холостой.\n"; }
        }

        if (playerHP <= 0) { gameLog += "\nВЫ МЕРТВЫ. Дилер победил."; return; }
        if (dealerHP <= 0) { gameLog += "\nДИЛЕР ПОВЕРЖЕН! Вы выиграли эту партию."; return; }

        if (!CheckRoundEnd()) DealerTurn();
    }

    private void DealerTurn() {
        gameLog += "\n[Ход Дилера]: ";
        int currentShell = shotgun[currentShellIndex];
        currentShellIndex++;
        bool dealerShootsSelf = (blankCount > liveCount && rnd.Next(0, 2) == 0);

        if (dealerShootsSelf) {
            if (currentShell == 1) { dealerHP--; liveCount--; gameLog += "Дилер рискнул, выстрелил в себя и СГОРЕЛ на боевом!"; } 
            else { blankCount--; gameLog += "Дилер стреляет в себя... *КЛИК*. Холостой! Он продолжает ход."; CheckRoundEnd(); DealerTurn(); }
        } else {
            if (currentShell == 1) { playerHP--; liveCount--; gameLog += "Дилер наводит ствол на вас... БАБАХ! Вы ранены."; } 
            else { blankCount--; gameLog += "Дилер стреляет в вас... *КЛИК*. Осечка! Ход переходит к вам."; }
        }

        if (playerHP <= 0) gameLog += "\n\nВЫ МЕРТВЫ. Дилер забрал ваши деньги.";
        CheckRoundEnd();
    }

    private bool CheckRoundEnd() {
        if (currentShellIndex >= totalShells && playerHP > 0 && dealerHP > 0) {
            gameLog += "\n\nПатроны закончились. Перезарядка ствола...";
            GenerateShells();
            return true;
        }
        return false;
    }

    private string GetHpStars(int hp) {
        string stars = "[ ";
        for (int i = 0; i < 3; i++) {
            if (i < hp) stars += "⚡️ "; else stars += "X ";
        }
        return stars + "]";
    }
}

public class Program {
    [STAThread]
    public static void Main() {
        Application.Run(new GameForm());
    }
}