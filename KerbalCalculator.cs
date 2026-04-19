// -------------------------------------------------------------------------------------------------
// KerbalCalculator.cs
//
// Based on public domain code by: Juan Sebastian Muñoz Arango
// http://www.pencilsquaregames.com/2013/10/calculator-for-unity3d/
// naruse@gmail.com
// 2013
//
// Kerbal Calculator KSP plugin.
// Copyright (C) 2014 Iván Atienza
// Updated 2025 for KSP 1.12.x compatibility (stock ApplicationLauncher)
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see http://www.gnu.org/licenses/.
// -------------------------------------------------------------------------------------------------

using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using KSP.UI.Screens;

namespace KerbalCalculator
{
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public class KerbalCalculator : MonoBehaviour
    {
        private Rect _calcsize;
        private string _keybind;
        private readonly float[] _registers = new float[2];
        private string _currentnumber = "0";
        private string _mem = "0";
        private const int _displayfontsize = 24;
        private const int _opfontsize = 15;
        private string _optoperform = "";
        private const int _maxdigits = 16;
        private bool _isfirst = true;
        private bool _clearscreen;
        private bool _visible;
        private string _version;
        private string _versionlastrun;
        private bool _useKspSkin;

        // Stock App Launcher
        private ApplicationLauncherButton _appButton;
        private static readonly string _iconPath = "KerbalCalculator/Textures/icon_off";

        private const ControlTypes BLOCK_ALL_CONTROLS =
            ControlTypes.ALL_SHIP_CONTROLS | ControlTypes.ACTIONS_ALL |
            ControlTypes.EVA_INPUT | ControlTypes.TIMEWARP |
            ControlTypes.MISC | ControlTypes.GROUPS_ALL |
            ControlTypes.CUSTOM_ACTION_GROUPS;

        void Awake()
        {
            LoadVersion();
            VersionCheck();
            LoadSettings();
        }

        void Start()
        {
            // Subscribe to the App Launcher event so we add our button
            // once the bar is ready (it may not exist in all scenes)
            GameEvents.onGUIApplicationLauncherReady.Add(OnAppLauncherReady);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(OnAppLauncherDestroyed);
        }

        private void OnAppLauncherReady()
        {
            if (_appButton != null) return; // already added

            _appButton = ApplicationLauncher.Instance.AddModApplication(
                onTrue:        () => { _visible = true; },   // button toggled ON
                onFalse:       () => { _visible = false; },  // button toggled OFF
                onHover:       null,
                onHoverOut:    null,
                onEnable:      null,
                onDisable:     null,
                visibleInScenes: ApplicationLauncher.AppScenes.ALWAYS,
                texture:       LoadIcon()
            );
        }

        private void OnAppLauncherDestroyed()
        {
            RemoveAppButton();
        }

        private Texture2D LoadIcon()
        {
            // GameDatabase holds all textures loaded from GameData folders
            Texture2D tex = GameDatabase.Instance.GetTexture(_iconPath, false);
            if (tex == null)
            {
                // Fallback: plain white 38x38 square so the button still appears
                tex = new Texture2D(38, 38);
            }
            return tex;
        }

        private void RemoveAppButton()
        {
            if (_appButton != null && ApplicationLauncher.Instance != null)
            {
                ApplicationLauncher.Instance.RemoveModApplication(_appButton);
                _appButton = null;
            }
        }

        void Update()
        {
            if (_visible)
            {
                GUI.FocusControl("KerbalCalculator");
                InputLockManager.SetControlLock(BLOCK_ALL_CONTROLS, "KerbalCalculator");
                GetInputFromCalc();
            }
            else
            {
                if (InputLockManager.GetControlLock("KerbalCalculator") == BLOCK_ALL_CONTROLS)
                    InputLockManager.RemoveControlLock("KerbalCalculator");
            }

            // Alt + keybind toggles the window
            if (Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(_keybind))
                ToggleWindow();
        }

        void OnDestroy()
        {
            SaveSettings();
            GameEvents.onGUIApplicationLauncherReady.Remove(OnAppLauncherReady);
            GameEvents.onGUIApplicationLauncherDestroyed.Remove(OnAppLauncherDestroyed);
            RemoveAppButton();
        }

        void OnGUI()
        {
            if (!_visible) return;

            GUISkin savedSkin = GUI.skin;
            GUI.skin = _useKspSkin ? HighLogic.Skin : savedSkin;

            _calcsize = GUI.Window(
                GUIUtility.GetControlID(0, FocusType.Passive),
                _calcsize,
                CalcWindow,
                "Kerbal Calculator"
            );

            GUI.skin = savedSkin;
        }

        void CalcWindow(int windowID)
        {
            GUI.SetNextControlName("KerbalCalculator");

            // Display
            int tmpSize = GUI.skin.GetStyle("TextField").fontSize;
            GUI.skin.GetStyle("TextField").fontSize = _displayfontsize;
            GUILayout.TextField(_currentnumber);
            GUI.skin.GetStyle("TextField").fontSize = tmpSize;

            tmpSize = GUI.skin.GetStyle("Label").fontSize;
            GUI.skin.GetStyle("Label").fontSize = _opfontsize;
            GUILayout.Label(_optoperform);
            GUI.skin.GetStyle("Label").fontSize = tmpSize;

            GUILayout.BeginVertical();

            var bOpts  = new[] { GUILayout.Width(47f), GUILayout.ExpandWidth(false), GUILayout.Height(30f), GUILayout.ExpandHeight(false) };
            var bOpts2 = new[] { GUILayout.Width(40f), GUILayout.ExpandWidth(false), GUILayout.Height(30f), GUILayout.ExpandHeight(false) };
            var bZero  = new[] { GUILayout.Width(98f), GUILayout.ExpandWidth(false), GUILayout.Height(30f), GUILayout.ExpandHeight(false) };
            var bBack  = new[] { GUILayout.Width(84f), GUILayout.ExpandWidth(false), GUILayout.Height(30f), GUILayout.ExpandHeight(false) };

            // Row 1
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("C",   bOpts))  ClearCalcData();
            if (GUILayout.Button("+/-", bOpts))  FlipSign();
            if (GUILayout.Button("/",   bOpts))  OperatorPressed("/");
            if (GUILayout.Button("x",   bOpts))  OperatorPressed("x");
            if (GUILayout.Button("log", bOpts2)) OperatorPressed("log");
            if (GUILayout.Button("ln",  bOpts2)) OperatorPressed("ln");
            GUILayout.EndHorizontal();

            // Row 2
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("7",    bOpts))  AppendNumber("7");
            if (GUILayout.Button("8",    bOpts))  AppendNumber("8");
            if (GUILayout.Button("9",    bOpts))  AppendNumber("9");
            if (GUILayout.Button("-",    bOpts))  OperatorPressed("-");
            if (GUILayout.Button("10^x", bOpts2)) OperatorPressed("10^x");
            if (GUILayout.Button("e^x",  bOpts2)) OperatorPressed("e^x");
            GUILayout.EndHorizontal();

            // Row 3
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("4", bOpts)) AppendNumber("4");
            if (GUILayout.Button("5", bOpts)) AppendNumber("5");
            if (GUILayout.Button("6", bOpts)) AppendNumber("6");
            if (GUILayout.Button("+", bOpts)) OperatorPressed("+");
            if (GUILayout.Button("π", bOpts2)) { ClearCalcData(); AppendNumber(Math.PI.ToString()); }
            if (GUILayout.Button("e", bOpts2)) { ClearCalcData(); AppendNumber(Math.E.ToString()); }
            GUILayout.EndHorizontal();

            // Row 4
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1", bOpts)) AppendNumber("1");
            if (GUILayout.Button("2", bOpts)) AppendNumber("2");
            if (GUILayout.Button("3", bOpts)) AppendNumber("3");
            GUI.contentColor = Color.green;
            if (GUILayout.Button("=", bOpts)) PerformOperation();
            GUI.contentColor = Color.white;
            if (GUILayout.Button("sin", bOpts2)) OperatorPressed("sin");
            if (GUILayout.Button("cos", bOpts2)) OperatorPressed("cos");
            GUILayout.EndHorizontal();

            // Row 5
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0", bZero)) AppendNumber("0");
            if (GUILayout.Button(".", bOpts))
            {
                if (!_currentnumber.Contains(".") || _clearscreen)
                    AppendNumber(".");
            }
            if (GUILayout.Button("acos", bOpts))  OperatorPressed("acos");
            if (GUILayout.Button("tan",  bOpts2)) OperatorPressed("tan");
            if (GUILayout.Button("sinh", bOpts2)) OperatorPressed("sinh");
            GUILayout.EndHorizontal();

            // Row 6
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("√x",  bOpts))  OperatorPressed("√x");
            if (GUILayout.Button("x^2", bOpts))  OperatorPressed("x^2");
            if (GUILayout.Button("1/x", bOpts))  OperatorPressed("1/x");
            if (GUILayout.Button("x^y", bOpts))  OperatorPressed("x^y");
            if (GUILayout.Button("cosh", bOpts2)) OperatorPressed("cosh");
            if (GUILayout.Button("tanh", bOpts2)) OperatorPressed("tanh");
            GUILayout.EndHorizontal();

            // Row 7
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("cot", bOpts))  OperatorPressed("cot");
            if (GUILayout.Button("sec", bOpts))  OperatorPressed("sec");
            if (GUILayout.Button("%",   bOpts))  OperatorPressed("%");
            if (GUILayout.Button("y√x", bOpts))  OperatorPressed("y√x");
            if (GUILayout.Button("asin", bOpts2)) OperatorPressed("asin");
            if (GUILayout.Button("atan", bOpts2)) OperatorPressed("atan");
            GUILayout.EndHorizontal();

            // Row 8
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("MS",  bOpts))  StoreMem();
            if (GUILayout.Button("MR",  bOpts))  RestoreMem();
            if (GUILayout.Button("csc", bOpts))  OperatorPressed("csc");
            if (GUILayout.Button("!",   bOpts))  OperatorPressed("!");
            if (GUILayout.Button("<--", bBack))  RemoveNumber();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();

            // Skin toggle & close buttons in title bar area
            if (GUI.Button(new Rect(20f, 2f, 22f, 16f), "S"))
                _useKspSkin = !_useKspSkin;

            if (GUI.Button(new Rect(2f, 2f, 13f, 13f), "X"))
                ToggleWindow();

            GUI.DragWindow();
        }

        // ── Calculator logic ────────────────────────────────────────────────

        private void FlipSign()
        {
            if (_currentnumber == "0") return;
            _currentnumber = _currentnumber[0] != '-'
                ? _currentnumber.Insert(0, "-")
                : _currentnumber.Remove(0, 1);

            _registers[_isfirst ? 0 : 1] = -_registers[_isfirst ? 0 : 1];
        }

        private void OperatorPressed(string op)
        {
            StoreCurrentNumberInReg(0);
            _isfirst    = false;
            _clearscreen = true;
            _optoperform = op;
        }

        private void ClearCalcData()
        {
            _isfirst     = true;
            _clearscreen = true;
            _optoperform = "";
            _currentnumber = "0";
            for (int i = 0; i < _registers.Length; i++)
                _registers[i] = 0;
        }

        private void PerformOperation()
        {
            switch (_optoperform)
            {
                case "+":    _currentnumber = (_registers[0] + _registers[1]).ToString(); break;
                case "-":    _currentnumber = (_registers[0] - _registers[1]).ToString(); break;
                case "x":    _currentnumber = (_registers[0] * _registers[1]).ToString(); break;
                case "/":    _currentnumber = _registers[1] != 0 ? (_registers[0] / _registers[1]).ToString() : "NaN"; break;
                case "√x":   _currentnumber = _registers[0] >= 0 ? Math.Sqrt(_registers[0]).ToString() : "NaN"; break;
                case "x^2":  _currentnumber = Math.Pow(_registers[0], 2).ToString(); break;
                case "1/x":  _currentnumber = _registers[0] != 0 ? (1f / _registers[0]).ToString() : "NaN"; break;
                case "x^y":  _currentnumber = Math.Pow(_registers[0], _registers[1]).ToString(); break;
                case "y√x":  _currentnumber = _registers[1] != 0 ? Math.Pow(_registers[0], 1.0 / _registers[1]).ToString() : "NaN"; break;
                case "%":    _currentnumber = (_registers[0] * _registers[1] / 100f).ToString(); break;
                case "log":  _currentnumber = _registers[0] > 0 ? Math.Log10(_registers[0]).ToString() : "NaN"; break;
                case "ln":   _currentnumber = _registers[0] > 0 ? Math.Log(_registers[0]).ToString() : "NaN"; break;
                case "10^x": _currentnumber = Math.Pow(10, _registers[0]).ToString(); break;
                case "e^x":  _currentnumber = Math.Pow(Math.E, _registers[0]).ToString(); break;
                case "sin":  _currentnumber = Math.Sin(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "cos":  _currentnumber = Math.Cos(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "tan":  _currentnumber = Math.Tan(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "sinh": _currentnumber = Math.Sinh(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "cosh": _currentnumber = Math.Cosh(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "tanh": _currentnumber = Math.Tanh(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "asin": _currentnumber = Math.Asin(_registers[0]) * (180 / Math.PI) + ""; break;
                case "acos": _currentnumber = Math.Acos(_registers[0]) * (180 / Math.PI) + ""; break;
                case "atan": _currentnumber = Math.Atan(_registers[0]) * (180 / Math.PI) + ""; break;
                case "!":    _currentnumber = MathHelper.fact(_registers[0]).ToString(); break;
                case "cot":  _currentnumber = MathHelper.Cotan(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "sec":  _currentnumber = MathHelper.Sec(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "csc":  _currentnumber = MathHelper.Cosec(_registers[0] * (Math.PI / 180)).ToString(); break;
                case "":     break;
                default:     Debug.LogError("[KerbalCalculator] Unknown operation: " + _optoperform); break;
            }

            if (_currentnumber != "NaN")
                StoreCurrentNumberInReg(0);

            _isfirst     = true;
            _clearscreen = true;
        }

        private void StoreCurrentNumberInReg(int reg)
        {
            if (float.TryParse(_currentnumber, NumberStyles.Any,
                CultureInfo.InvariantCulture, out float val))
                _registers[reg] = val;
        }

        private void AppendNumber(string s)
        {
            if (_currentnumber == "0" || _clearscreen)
                _currentnumber = s == "." ? "0." : s;
            else if (_currentnumber.Length < _maxdigits)
                _currentnumber += s;

            if (_clearscreen) _clearscreen = false;
            StoreCurrentNumberInReg(_isfirst ? 0 : 1);
        }

        private void RemoveNumber()
        {
            _currentnumber = _currentnumber.Length == 1
                ? "0"
                : _currentnumber.Remove(_currentnumber.Length - 1);

            if (_clearscreen) _clearscreen = false;
            StoreCurrentNumberInReg(_isfirst ? 0 : 1);
        }

        private void StoreMem()   { _mem = _currentnumber; }

        private void RestoreMem()
        {
            _currentnumber = _mem;
            if (_clearscreen) _clearscreen = false;
            StoreCurrentNumberInReg(_isfirst ? 0 : 1);
        }

        // ── Keyboard input ──────────────────────────────────────────────────

        private void GetInputFromCalc()
        {
            if (Input.GetKeyDown(KeyCode.Keypad0) || Input.GetKeyDown(KeyCode.Alpha0)) AppendNumber("0");
            if (Input.GetKeyDown(KeyCode.Keypad1) || Input.GetKeyDown(KeyCode.Alpha1)) AppendNumber("1");
            if (Input.GetKeyDown(KeyCode.Keypad2) || Input.GetKeyDown(KeyCode.Alpha2)) AppendNumber("2");
            if (Input.GetKeyDown(KeyCode.Keypad3) || Input.GetKeyDown(KeyCode.Alpha3)) AppendNumber("3");
            if (Input.GetKeyDown(KeyCode.Keypad4) || Input.GetKeyDown(KeyCode.Alpha4)) AppendNumber("4");
            if (Input.GetKeyDown(KeyCode.Keypad5) || Input.GetKeyDown(KeyCode.Alpha5)) AppendNumber("5");
            if (Input.GetKeyDown(KeyCode.Keypad6) || Input.GetKeyDown(KeyCode.Alpha6)) AppendNumber("6");
            if (Input.GetKeyDown(KeyCode.Keypad7) || Input.GetKeyDown(KeyCode.Alpha7)) AppendNumber("7");
            if (Input.GetKeyDown(KeyCode.Keypad8) || Input.GetKeyDown(KeyCode.Alpha8)) AppendNumber("8");
            if (Input.GetKeyDown(KeyCode.Keypad9) || Input.GetKeyDown(KeyCode.Alpha9)) AppendNumber("9");
            if (Input.GetKeyDown(KeyCode.C))                                            ClearCalcData();
            if (Input.GetKeyDown(KeyCode.KeypadPeriod) || Input.GetKeyDown(KeyCode.Period))
                if (!_currentnumber.Contains(".") || _clearscreen) AppendNumber(".");
            if (Input.GetKeyDown(KeyCode.KeypadDivide)   || Input.GetKeyDown(KeyCode.Slash))    OperatorPressed("/");
            if (Input.GetKeyDown(KeyCode.KeypadMultiply) || Input.GetKeyDown(KeyCode.Asterisk))  OperatorPressed("x");
            if (Input.GetKeyDown(KeyCode.KeypadPlus)     || Input.GetKeyDown(KeyCode.Plus))      OperatorPressed("+");
            if (Input.GetKeyDown(KeyCode.KeypadMinus)    || Input.GetKeyDown(KeyCode.Minus))     OperatorPressed("-");
            if (Input.GetKeyDown(KeyCode.Return)         || Input.GetKeyDown(KeyCode.KeypadEnter)) PerformOperation();
            if (Input.GetKeyDown(KeyCode.Backspace))                                              RemoveNumber();
        }

        // ── Settings persistence ────────────────────────────────────────────

        private void LoadSettings()
        {
            KSPLog.print("[KerbalCalculator] Loading config...");
            var cfg = KSP.IO.PluginConfiguration.CreateForType<KerbalCalculator>();
            cfg.load();
            _calcsize      = cfg.GetValue("windowpos", new Rect(360, 20, 308, 365));
            _keybind       = cfg.GetValue("keybind", "k");
            _versionlastrun = cfg.GetValue<string>("version");
            _useKspSkin    = cfg.GetValue<bool>("KSPSkin", false);
            KSPLog.print("[KerbalCalculator] Config loaded.");
        }

        private void SaveSettings()
        {
            KSPLog.print("[KerbalCalculator] Saving config...");
            var cfg = KSP.IO.PluginConfiguration.CreateForType<KerbalCalculator>();
            cfg.SetValue("windowpos", _calcsize);
            cfg.SetValue("keybind",   _keybind);
            cfg.SetValue("version",   _version);
            cfg.SetValue("KSPSkin",   _useKspSkin);
            cfg.save();
            KSPLog.print("[KerbalCalculator] Config saved.");
        }

        // ── Misc helpers ────────────────────────────────────────────────────

        private void ToggleWindow()
        {
            _visible = !_visible;

            // Keep the App Launcher button state in sync
            if (_appButton != null)
            {
                if (_visible) _appButton.SetTrue(makeCall: false);
                else          _appButton.SetFalse(makeCall: false);
            }
        }

        private void VersionCheck()
        {
            _version = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            print("[KerbalCalculator] version: " + _version);
            if (_version != _versionlastrun && KSP.IO.File.Exists<KerbalCalculator>("config.xml"))
                KSP.IO.File.Delete<KerbalCalculator>("config.xml");
        }

        private void LoadVersion()
        {
            var cfg = KSP.IO.PluginConfiguration.CreateForType<KerbalCalculator>();
            cfg.load();
            _versionlastrun = cfg.GetValue<string>("version");
        }
    }
}
