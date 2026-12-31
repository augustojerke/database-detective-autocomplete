using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DatabaseDetective.Autocomplete
{
    [BepInPlugin(Id, "Database Detective Autocomplete", Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "databasedetective.autocomplete";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<int> MinChars;
        internal static ConfigEntry<int> MaxRows;
        internal static ConfigEntry<bool> AcceptWithEnter;

        private void Awake()
        {
            Log = Logger;
            MinChars = Config.Bind("Suggestions", "MinChars", 1,
                new ConfigDescription("Letters typed before the list opens.", new AcceptableValueRange<int>(1, 5)));
            MaxRows = Config.Bind("Suggestions", "MaxRows", 8,
                new ConfigDescription("Rows visible at the same time.", new AcceptableValueRange<int>(3, 15)));
            AcceptWithEnter = Config.Bind("Suggestions", "AcceptWithEnter", true,
                "Enter also accepts the selected suggestion. Tab always does.");

            var harmony = new Harmony(Id);
            harmony.PatchAll(typeof(EditorStartPatch));
            harmony.PatchAll(typeof(KeyPressedPatch));
            harmony.PatchAll(typeof(CancelPatch));
            Log.LogInfo($"Autocomplete {Version} loaded.");
        }
    }

    /// <summary>Attaches the autocomplete to the game's SQL editor.</summary>
    [HarmonyPatch(typeof(QueryInputUtils), "Start")]
    internal static class EditorStartPatch
    {
        private static void Postfix(TMP_InputField ___queryInput, PanelManager ___tableManager)
        {
            if (___queryInput == null || ___tableManager == null)
            {
                Plugin.Log.LogWarning("SQL editor not found; autocomplete is off.");
                return;
            }
            if (___queryInput.GetComponent<EditorAutocomplete>() != null) return;
            ___queryInput.gameObject.AddComponent<EditorAutocomplete>().Init(___queryInput, ___tableManager);
            Plugin.Log.LogInfo("Attached to the SQL editor.");
        }
    }

    [HarmonyPatch(typeof(TMP_InputField), "KeyPressed")]
    internal static class KeyPressedPatch
    {
        // Skipping the original leaves the result at 0, which is EditState.Continue.
        private static bool Prefix(TMP_InputField __instance, Event evt, out string __state)
        {
            __state = null;
            if (!EditorAutocomplete.TryGet(__instance, out EditorAutocomplete editor)) return true;
            __state = __instance.text;
            return !editor.HandleKey(evt);
        }

        private static void Postfix(TMP_InputField __instance, string __state)
        {
            if (__state != null && EditorAutocomplete.TryGet(__instance, out EditorAutocomplete editor))
                editor.AfterKey(__state);
        }
    }

    /// <summary>Esc closes the list first, without leaving the editor.</summary>
    [HarmonyPatch(typeof(TMP_InputField), nameof(TMP_InputField.OnCancel))]
    internal static class CancelPatch
    {
        private static bool Prefix(TMP_InputField __instance) =>
            !EditorAutocomplete.TryGet(__instance, out EditorAutocomplete editor) || !editor.HandleCancel();
    }

    internal sealed class EditorAutocomplete : MonoBehaviour
    {
        private static readonly Dictionary<TMP_InputField, EditorAutocomplete> Editors =
            new Dictionary<TMP_InputField, EditorAutocomplete>();

        private TMP_InputField input;
        private PanelManager tables;
        private SuggestionPopup popup;
        private SuggestionResult current = SuggestionResult.None;
        private string knownText = "";
        private int knownCaret;
        private bool refresh;
        private int swallowFrame = -10;
        private int cancelFrame = -10;

        public static bool TryGet(TMP_InputField field, out EditorAutocomplete editor) =>
            Editors.TryGetValue(field, out editor) && editor != null && editor.isActiveAndEnabled;

        public void Init(TMP_InputField field, PanelManager tableManager)
        {
            input = field;
            tables = tableManager;
            Editors[field] = this;
        }

        private bool IsOpen => popup != null && popup.IsOpen;

        /// <summary>Returns true when the key was used by the list.</summary>
        public bool HandleKey(Event evt)
        {
            // Windows sends Tab and Enter twice: the key, then its character.
            if (evt.keyCode == KeyCode.None && Time.frameCount - swallowFrame <= 1 &&
                (evt.character == '\t' || evt.character == '\n' || evt.character == '\r'))
                return true;
            if (evt.keyCode == KeyCode.Escape && Time.frameCount - cancelFrame <= 1) return true;
            if (!IsOpen || evt.control || evt.command || evt.alt) return false;

            switch (evt.keyCode)
            {
                case KeyCode.UpArrow: popup.Move(-1); return true;
                case KeyCode.DownArrow: popup.Move(1); return true;
                case KeyCode.PageUp: popup.Move(-Plugin.MaxRows.Value, false); return true;
                case KeyCode.PageDown: popup.Move(Plugin.MaxRows.Value, false); return true;
                case KeyCode.Escape: return HandleCancel();
                case KeyCode.Tab:
                    if (evt.shift) return false;
                    Accept(popup.Selected);
                    return true;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    if (evt.shift || !Plugin.AcceptWithEnter.Value) return false;
                    Accept(popup.Selected);
                    return true;
                default:
                    return false;
            }
        }

        public bool HandleCancel()
        {
            if (!IsOpen) return Time.frameCount - cancelFrame <= 1;
            cancelFrame = Time.frameCount;
            Close();
            return true;
        }

        public void AfterKey(string textBefore)
        {
            // Only react to typing or deleting one character, not to paste, undo or tab changes.
            if (Math.Abs(input.text.Length - textBefore.Length) == 1) refresh = true;
        }

        private void Accept(Suggestion suggestion)
        {
            swallowFrame = Time.frameCount;
            if (suggestion == null) { Close(); return; }
            string text = input.text;
            int start = current.WordStart;
            int end = start + current.Word.Length;
            if (end > text.Length || text.Substring(start, end - start) != current.Word) { Close(); return; }

            input.text = text.Substring(0, start) + suggestion.Text + text.Substring(end);
            input.stringPosition = start + suggestion.Text.Length;
            input.ForceLabelUpdate();
            Close();
        }

        private void Close()
        {
            refresh = false;
            current = SuggestionResult.None;
            if (popup != null) popup.Hide();
            knownText = input.text;
            knownCaret = input.stringPosition;
        }

        private void LateUpdate()
        {
            if (input == null) return;
            try
            {
                if (refresh)
                {
                    refresh = false;
                    Refresh();
                }
                else if (IsOpen && (!input.isFocused || input.text != knownText || input.stringPosition != knownCaret))
                {
                    Close();
                }
            }
            catch (Exception error)
            {
                Plugin.Log.LogError("Autocomplete turned off after an error: " + error);
                if (popup != null) popup.Hide();
                enabled = false;
            }
        }

        private void Refresh()
        {
            knownText = input.text;
            knownCaret = input.stringPosition;
            bool hasSelection = input.selectionStringAnchorPosition != input.selectionStringFocusPosition;
            current = hasSelection || !input.isFocused
                ? SuggestionResult.None
                : SuggestionEngine.Suggest(knownText, knownCaret, VisibleTables(), Plugin.MinChars.Value);

            if (current.Items.Count == 0)
            {
                if (popup != null) popup.Hide();
                return;
            }
            if (popup == null) popup = new SuggestionPopup(input, Accept);
            popup.Show(current.Items, input.caretPosition - current.Word.Length);
        }

        /// <summary>
        /// Uses the same list the game uses to colour names, so tables the player has
        /// not found yet are never revealed. Unsaved results cannot be queried.
        /// </summary>
        private Dictionary<string, string[]> VisibleTables()
        {
            var result = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in tables.GetTableNames())
            {
                if (!tables.IsSavedPanel(name)) continue;
                string[] columns = tables.GetColumnNames(name);
                if (columns != null) result[name] = columns;
            }
            return result;
        }

        private void OnDisable()
        {
            if (popup != null) popup.Hide();
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(input, null)) Editors.Remove(input);
        }
    }
}
