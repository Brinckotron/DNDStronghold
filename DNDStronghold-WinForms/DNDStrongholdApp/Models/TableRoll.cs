using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace DNDStrongholdApp.Models
{
    public enum TableDie
    {
        D20,
        D100
    }

    public enum RollBonusKind
    {
        Flat,
        Skill,
        Building,
        Morale,
        Reputation,
        Crew,
        Workers,
        Project
    }

    /// <summary>One bonus added to a die face the players rolled at the table.</summary>
    public class RollBonus
    {
        public RollBonusKind Kind { get; set; }
        public int Amount { get; set; }
        /// <summary>Flat label, skill name, worker type, or project name.</summary>
        public string Text { get; set; } = string.Empty;
        /// <summary>Building type. Empty means the whole stronghold, where that is allowed.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Post { get; set; } = string.Empty;
        /// <summary>Project. Skill totaled for the workers on that project. Empty means the number of workers.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Skill { get; set; } = string.Empty;
        /// <summary>Skill bonuses are halved, rounding down.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Half { get; set; }
        /// <summary>When this list has anything in it, the bonus is added only if the tests pass.</summary>
        public List<EventCondition> Conditions { get; set; } = new List<EventCondition>();

        public RollBonus Copy() => new RollBonus
        {
            Kind = Kind,
            Amount = Amount,
            Text = Text,
            Post = Post,
            Skill = Skill,
            Half = Half,
            Conditions = Conditions?.Select(condition => condition.Copy()).ToList() ?? new List<EventCondition>()
        };

        public override string ToString()
        {
            string text = Kind switch
            {
                RollBonusKind.Flat => (string.IsNullOrWhiteSpace(Text) ? "Flat" : Text.Trim()) + " " + Signed(Amount),
                RollBonusKind.Skill => SkillPhrase("best"),
                RollBonusKind.Crew => SkillPhrase("crew"),
                RollBonusKind.Building => (string.IsNullOrWhiteSpace(Text) ? "Building" : Text.Trim()) + " level",
                RollBonusKind.Morale => "Morale",
                RollBonusKind.Reputation => "Reputation",
                RollBonusKind.Workers => WorkerPhrase(),
                RollBonusKind.Project => ProjectPhrase(),
                _ => Kind.ToString()
            };
            string when = ConditionScript.Inline(Conditions);
            return when.Length == 0 ? text : text + " when " + when;
        }

        private string SkillPhrase(string how)
        {
            string skill = string.IsNullOrWhiteSpace(Text) ? "Skill" : Text.Trim();
            string where = string.IsNullOrWhiteSpace(Post) ? "" : " at " + Post.Trim();
            string half = Half ? ", half" : "";
            return $"{skill}{where} ({how}{half})";
        }

        private string WorkerPhrase()
        {
            string who = string.IsNullOrWhiteSpace(Text) ? "Workers" : Text.Trim();
            return string.IsNullOrWhiteSpace(Post) ? who : who + " at " + Post.Trim();
        }

        private string ProjectPhrase()
        {
            string project = string.IsNullOrWhiteSpace(Text) ? "Project" : Text.Trim();
            string where = string.IsNullOrWhiteSpace(Post) ? "" : " at " + Post.Trim();
            if (string.IsNullOrWhiteSpace(Skill)) return project + where;
            return project + where + ", " + Skill.Trim() + (Half ? " (half)" : "");
        }

        private static string Signed(int value) => value > 0 ? "+" + value : value.ToString();
    }

    /// <summary>A die the players roll physically. The app adds the bonuses and compares the total with the DC.</summary>
    public class TableRollSpec
    {
        public string Name { get; set; } = "Roll";
        public TableDie Die { get; set; } = TableDie.D20;
        public int DC { get; set; } = 12;
        /// <summary>When set, the table can change the die, the bonuses, the DC, and the notes before the face is entered.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Custom { get; set; }
        public string Prompt { get; set; } = string.Empty;
        public List<RollBonus> Bonuses { get; set; } = new List<RollBonus>();
        public string SuccessNote { get; set; } = string.Empty;
        public string FailureNote { get; set; } = string.Empty;
        public List<EventEffect> SuccessEffects { get; set; } = new List<EventEffect>();
        public List<EventEffect> FailureEffects { get; set; } = new List<EventEffect>();

        public int Sides => Die == TableDie.D100 ? 100 : 20;

        public void Prepare()
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "Roll" : Name.Trim();
            if (Die != TableDie.D100) Die = TableDie.D20;
            DC = Math.Clamp(DC, 0, 200);
            Prompt = Prompt?.Trim() ?? string.Empty;
            SuccessNote = SuccessNote?.Trim() ?? string.Empty;
            FailureNote = FailureNote?.Trim() ?? string.Empty;
            Bonuses ??= new List<RollBonus>();
            Bonuses.RemoveAll(bonus => bonus == null || !bonus.WorthKeeping());
            foreach (var bonus in Bonuses)
            {
                bonus.Text = bonus.Text?.Trim() ?? string.Empty;
                bonus.Post = bonus.Post?.Trim() ?? string.Empty;
                bonus.Skill = bonus.Skill?.Trim() ?? string.Empty;
                bonus.Conditions ??= new List<EventCondition>();
            }
            SuccessEffects ??= new List<EventEffect>();
            FailureEffects ??= new List<EventEffect>();
        }

        public TableRollSpec Copy() => new TableRollSpec
        {
            Name = Name,
            Die = Die,
            DC = DC,
            Custom = Custom,
            Prompt = Prompt,
            SuccessNote = SuccessNote,
            FailureNote = FailureNote,
            Bonuses = Bonuses?.Select(bonus => bonus.Copy()).ToList() ?? new List<RollBonus>(),
            SuccessEffects = SuccessEffects ?? new List<EventEffect>(),
            FailureEffects = FailureEffects ?? new List<EventEffect>()
        };
    }

    /// <summary>The face that was typed, plus the bonuses that were added.</summary>
    public class TableRollResult
    {
        public string Name { get; set; } = string.Empty;
        public int Sides { get; set; } = 20;
        public int Face { get; set; }
        public int Bonus { get; set; }
        public int DC { get; set; }

        [JsonIgnore]
        public int Total => Face + Bonus;

        [JsonIgnore]
        public bool Success => Total >= DC;

        public TableRollResult Copy() => new TableRollResult
        {
            Name = Name,
            Sides = Sides,
            Face = Face,
            Bonus = Bonus,
            DC = DC
        };

        public string Sentence()
        {
            string name = string.IsNullOrWhiteSpace(Name) ? "Roll" : Name.Trim();
            string bonus = Bonus > 0 ? "+" + Bonus : Bonus.ToString();
            string outcome = Success ? "Success" : "Failure";
            return $"{name}: d{Sides} {Face} {bonus} = {Total} vs DC {DC}. {outcome}.";
        }
    }

    public sealed class AskedRoll
    {
        public TableRollSpec Spec { get; }
        public TableRollResult Result { get; }
        public IReadOnlyList<(string Label, int Amount)> Lines { get; }

        public AskedRoll(TableRollSpec spec, TableRollResult result, IReadOnlyList<(string Label, int Amount)>? lines = null)
        {
            Spec = spec;
            Result = result;
            Lines = lines ?? new List<(string, int)>();
        }
    }

    internal static class RollBonusRules
    {
        public static bool WorthKeeping(this RollBonus bonus)
        {
            switch (bonus.Kind)
            {
                case RollBonusKind.Flat:
                    return bonus.Amount != 0;
                case RollBonusKind.Skill:
                    return !string.IsNullOrWhiteSpace(bonus.Text);
                case RollBonusKind.Crew:
                case RollBonusKind.Project:
                    return !string.IsNullOrWhiteSpace(bonus.Text) && !string.IsNullOrWhiteSpace(bonus.Post);
                case RollBonusKind.Building:
                case RollBonusKind.Workers:
                    return !string.IsNullOrWhiteSpace(bonus.Text);
                default:
                    return true;
            }
        }
    }
}
