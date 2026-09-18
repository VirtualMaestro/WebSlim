using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using WebSlim.BuildLevers.Guard;

namespace WebSlim.BuildLevers.Core
{
    /// <summary>
    /// What the levers reported for one build, and the deny-list that follows from it.
    /// <para>
    /// Written to disk rather than kept in a static: the preprocess and postprocess callbacks can
    /// be separated by a domain reload, and static state does not survive that. This is the same
    /// reason the host project's build-mode toggle keeps a sidecar state file.
    /// </para>
    /// </summary>
    [Serializable]
    public sealed class LeverRunRecord
    {
        public const string DefaultPath = "Temp/webslim-lever-run.json";

        [SerializeField] private List<string> leverIds = new List<string>();
        [SerializeField] private List<LeverOutcome> leverOutcomes = new List<LeverOutcome>();
        [SerializeField] private List<string> denyPatterns = new List<string>();
        [SerializeField] private List<string> denyOwners = new List<string>();
        [SerializeField] private List<string> denyReasons = new List<string>();
        [SerializeField] private List<long> denyBudgets = new List<long>();
        [SerializeField] private List<string> notes = new List<string>();
        [SerializeField] private bool guardEnabled = true;

        public IReadOnlyDictionary<string, LeverOutcome> Outcomes
        {
            get
            {
                var map = new Dictionary<string, LeverOutcome>(StringComparer.Ordinal);

                for (var i = 0; i < leverIds.Count && i < leverOutcomes.Count; i++)
                    map[leverIds[i]] = leverOutcomes[i];

                return map;
            }
        }

        public IReadOnlyList<DenyListEntry> ActiveDenyList
        {
            get
            {
                var entries = new List<DenyListEntry>(denyPatterns.Count);

                for (var i = 0; i < denyPatterns.Count; i++)
                    entries.Add(new DenyListEntry(denyPatterns[i],
                        i < denyOwners.Count ? denyOwners[i] : "user",
                        i < denyReasons.Count ? denyReasons[i] : string.Empty,
                        i < denyBudgets.Count ? denyBudgets[i] : 0));

                return entries;
            }
        }

        /// <summary>False for a levers-off build, which is supposed to contain every denied asset.</summary>
        public bool GuardEnabled
        {
            get => guardEnabled;
            set => guardEnabled = value;
        }

        /// <summary>
        /// Numbers a lever measured that the guard cannot check by asset presence — cleared shader
        /// variants, a wasm delta. Without these, a lever whose effect is invisible in packedAssets
        /// has no record at all, which is the shape of failure this package exists to prevent.
        /// </summary>
        public IReadOnlyList<string> Notes => notes;

        public void Note(string text)
        {
            if (string.IsNullOrWhiteSpace(text) == false)
                notes.Add(text);
        }

        public void Record(string leverId, LeverOutcome outcome)
        {
            if (string.IsNullOrEmpty(leverId))
                throw new ArgumentException("A run record entry needs a lever id.", nameof(leverId));

            leverIds.Add(leverId);
            leverOutcomes.Add(outcome);
        }

        /// <summary>
        /// Corrects an outcome after the fact. A lever whose strippers run later than it does
        /// cannot know its own outcome when it reports one; the honest answer arrives after the
        /// build, and the guard must see it rather than the optimistic one.
        /// </summary>
        public void SetOutcome(string leverId, LeverOutcome outcome)
        {
            var at = leverIds.IndexOf(leverId);

            if (at < 0 || at >= leverOutcomes.Count)
                throw new ArgumentException($"No outcome recorded for lever '{leverId}'.",
                    nameof(leverId));

            leverOutcomes[at] = outcome;
        }

        /// <summary>Drops a lever's deny entries, for when its outcome is corrected away from Applied.</summary>
        public void RemoveDenyEntriesOwnedBy(string leverId)
        {
            for (var i = denyPatterns.Count - 1; i >= 0; i--)
            {
                if (i >= denyOwners.Count || string.Equals(denyOwners[i], leverId, StringComparison.Ordinal) == false)
                    continue;

                denyPatterns.RemoveAt(i);
                denyOwners.RemoveAt(i);

                if (i < denyReasons.Count)
                    denyReasons.RemoveAt(i);

                if (i < denyBudgets.Count)
                    denyBudgets.RemoveAt(i);
            }
        }

        public void Deny(DenyListEntry entry)
        {
            denyPatterns.Add(entry.Pattern);
            denyOwners.Add(entry.LeverId);
            denyReasons.Add(entry.Reason);
            denyBudgets.Add(entry.MaxPackedBytes);
        }

        public bool Save(string path)
        {
            try
            {
                var directory = Path.GetDirectoryName(path);

                if (string.IsNullOrEmpty(directory) == false)
                    Directory.CreateDirectory(directory);

                File.WriteAllText(path, EditorJsonUtility.ToJson(this, true));
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[WebSlim] Could not write the lever run record to '{path}': " +
                    $"{exception.Message}. The guard will have nothing to check against.");
                return false;
            }
        }

        /// <summary>
        /// Null when the file is missing or unreadable. The caller warns and continues: a guard
        /// that crashes is worse than a guard that says it could not run.
        /// </summary>
        public static LeverRunRecord Load(string path, out string failure)
        {
            failure = null;

            try
            {
                if (File.Exists(path) == false)
                {
                    failure = "the file does not exist";
                    return null;
                }

                var record = new LeverRunRecord();
                EditorJsonUtility.FromJsonOverwrite(File.ReadAllText(path), record);
                return record;
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                return null;
            }
        }
    }
}
