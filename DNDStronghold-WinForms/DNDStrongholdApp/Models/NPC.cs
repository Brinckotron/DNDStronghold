using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DNDStrongholdApp.Models
{
    public class NPC
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public NPCType Type { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public NPCGender Gender { get; set; } = NPCGender.Male;
        public List<Skill> Skills
        {
            get => _skills ??= new List<Skill>();
            set => _skills = value ?? new List<Skill>();
        }
        private List<Skill> _skills = new List<Skill>();

        public NPCAssignment Assignment
        {
            get => _assignment ??= new NPCAssignment();
            set => _assignment = value ?? new NPCAssignment();
        }
        private NPCAssignment _assignment = new NPCAssignment();

        public List<ResourceCost> UpkeepCost
        {
            get => _upkeepCost ??= new List<ResourceCost>();
            set => _upkeepCost = value ?? new List<ResourceCost>();
        }
        private List<ResourceCost> _upkeepCost = new List<ResourceCost>();

        public List<NPCState> States
        {
            get => _states ??= new List<NPCState>();
            set => _states = value ?? new List<NPCState>();
        }
        private List<NPCState> _states = new List<NPCState>();

        public List<NPCTrait> Traits
        {
            get => _traits ??= new List<NPCTrait>();
            set => _traits = value ?? new List<NPCTrait>();
        }
        private List<NPCTrait> _traits = new List<NPCTrait>();
        public int Age { get; set; } = 20; // Starting age
        public bool IsAlive { get; set; } = true;
        public bool Hero { get; set; }
        /// <summary>Hero hit points. A max of 0 means this hero is not tracked in hit points.</summary>
        public int HitPoints { get; set; }
        public int MaxHitPoints { get; set; }
        public bool Spellcaster { get; set; }
        public bool MagicAssist { get; set; } // Opt-in: this caster's magic can speed up building work
        public int Level { get; set; } = 1; // NPC level, starts at 1
        public NPCStatus Status { get; set; } = NPCStatus.Available; // Current status of the NPC
        public Bio Bio { get; set; } = new Bio(); // NPC biography/description
        
        // Hunger system properties
        public HungerStatus HungerState { get; set; } = HungerStatus.WellFed;
        public int StarvationProgress { get; set; } = 0; // Progress toward starvation (0-4+)
        public RationLevel RationLevel { get; set; } = RationLevel.Full; // Default to full rations

        // Magic. Spent rather than remaining so old saves load at a full pool and the
        // pool self-corrects if the underlying skill level changes mid-week.
        public int HealPointsUsed { get; set; } = 0;
        public int SpellPointsUsed { get; set; } = 0;

        [JsonIgnore]
        public int FaithLevel => Spellcaster ? GetSkillLevel("Faith") : 0;

        [JsonIgnore]
        public int ArcanaLevel => Spellcaster ? GetSkillLevel("Arcana") : 0;

        [JsonIgnore]
        public int SpellcastingLevel => Math.Max(FaithLevel, ArcanaLevel);

        // Separate from Spellcaster: plenty of casters have no business hurrying masonry.
        [JsonIgnore]
        public bool CanMagicAssist => Spellcaster && MagicAssist && SpellcastingLevel >= 1;

        [JsonIgnore]
        public int HealPointsRemaining => Math.Max(0, FaithLevel - HealPointsUsed);

        [JsonIgnore]
        public int SpellPointsRemaining => Math.Max(0, ArcanaLevel - SpellPointsUsed);

        public int GetSkillLevel(string skillName)
        {
            if (string.IsNullOrEmpty(skillName)) return 0;
            return Skills.FirstOrDefault(s => s.Name == skillName)?.Level ?? 0;
        }

        public bool HasTrait(NPCTraitType traitType) => Traits.Any(t => t.Type == traitType);

        // Avoid character generation; only the inputs to assignment calculations are needed.
        internal NPC CopyForAssignment()
        {
            var copy = (NPC)MemberwiseClone();
            copy.Bio = new Bio();
            copy.Assignment = new NPCAssignment
            {
                Type = Assignment.Type, TargetId = Assignment.TargetId, TargetName = Assignment.TargetName
            };
            copy.Skills = Skills.Select(s => new Skill
            {
                Name = s.Name, Level = s.Level, Type = s.Type, IsLearned = s.IsLearned
            }).ToList();
            copy.States = States.Select(s => new NPCState { Type = s.Type }).ToList();
            copy.Traits = Traits.Select(t => new NPCTrait { Type = t.Type }).ToList();
            copy.UpkeepCost = UpkeepCost.Select(c => new ResourceCost
            {
                ResourceType = c.ResourceType, Amount = c.Amount
            }).ToList();
            return copy;
        }

        // Constructor for a new NPC
        public NPC(NPCType type, string name = "")
        {
            Type = type;
            if (!string.IsNullOrEmpty(name))
            {
                Name = name;
            }
            else
            {
                // Randomly assign gender before generating name
                Random random = new Random();
                Gender = random.Next(2) == 0 ? NPCGender.Male : NPCGender.Female;
                Name = GenerateRandomName();
            }
            InitializeSkills();
            UpdateUpkeepCosts(); // Initialize upkeep costs
        }

        // Generate a procedural bio for this NPC
        public void GenerateBio()
        {
            try
            {
                var bioGenerator = new Services.BioGeneratorService();
                Bio.GenerateFromService(bioGenerator, this);
            }
            catch
            {
                // If bio generation fails, leave bio empty
                Bio = new Bio();
            }
        }

        // Initialize all skills at level 0
        private void InitializeSkills()
        {
            EnsureSkillsInitialized();

            // Set initial skill levels and specializations based on NPC type
            switch (Type)
            {
                case NPCType.Peasant:
                    // Peasants start with no special skills or specializations
                    break;
                    
                case NPCType.Laborer:
                    Skills.Find(s => s.Name == "Construction").Level = 1;
                    SetSkillSpecialization("Construction", 0.2f);
                    SetSkillSpecialization("Labor", 0.2f);
                    break;
                    
                case NPCType.Farmer:
                    Skills.Find(s => s.Name == "Farming").Level = 1;
                    SetSkillSpecialization("Farming", 0.2f);
                    SetSkillSpecialization("Labor", 0.2f);
                    break;
                    
                case NPCType.Militia:
                    Skills.Find(s => s.Name == "Combat").Level = 1;
                    SetSkillSpecialization("Combat", 0.2f);
                    SetSkillSpecialization("Perception", 0.2f);
                    break;
                    
                case NPCType.Scout:
                    Skills.Find(s => s.Name == "Survival").Level = 1;
                    SetSkillSpecialization("Survival", 0.2f);
                    SetSkillSpecialization("Perception", 0.2f);
                    break;
                    
                case NPCType.Artisan:
                    Skills.Find(s => s.Name == "Crafting").Level = 1;
                    SetSkillSpecialization("Crafting", 0.2f);
                    SetSkillSpecialization("Labor", 0.2f);
                    break;
                    
                case NPCType.Scholar:
                    Skills.Find(s => s.Name == "Lore").Level = 1;
                    SetSkillSpecialization("Lore", 0.2f);
                    SetSkillSpecialization("Research", 0.2f);
                    break;
                    
                case NPCType.Merchant:
                    Skills.Find(s => s.Name == "Trade").Level = 1;
                    SetSkillSpecialization("Trade", 0.2f);
                    SetSkillSpecialization("Connections", 0.2f);
                    break;
                    
                case NPCType.Administrator:
                    Skills.Find(s => s.Name == "Administration").Level = 1;
                    SetSkillSpecialization("Administration", 0.3f);
                    SetSkillSpecialization("Connections", 0.3f);
                    break;
            }
        }

        // Add any skill missing from this NPC's list at level 0. New NPCs start empty;
        // NPCs restored from a save made before a skill existed are missing that skill.
        public void EnsureSkillsInitialized()
        {
            foreach (string skillName in Enum.GetNames(typeof(BasicSkill)))
            {
                if (Skills.Any(s => s.Name == skillName)) continue;

                Skills.Add(new Skill
                {
                    Name = skillName,
                    Description = $"Basic {skillName} skill",
                    Type = SkillType.Basic
                });
            }

            foreach (string skillName in Enum.GetNames(typeof(AdvancedSkill)))
            {
                if (Skills.Any(s => s.Name == skillName)) continue;

                Skills.Add(new Skill
                {
                    Name = skillName,
                    Description = $"Advanced {skillName} skill",
                    Type = SkillType.Advanced
                });
            }
        }

        // Set specialization for a skill
        private void SetSkillSpecialization(string skillName, float specialization)
        {
            var skill = Skills.Find(s => s.Name == skillName);
            if (skill != null)
            {
                skill.Specialization = specialization;
            }
        }

        // Calculate upkeep costs based on skills and traits
        public void UpdateUpkeepCosts()
        {
            UpkeepCost.Clear();

            // Base food cost
            int foodCost = 2;
            // Base gold cost is highest skill level (minimum 1)
            int goldCost = Math.Max(1, Skills.Max(s => s.Level));

            // Apply trait modifiers
            foreach (var trait in Traits)
            {
                switch (trait.Type)
                {
                    case NPCTraitType.Expensive:
                        goldCost += 1;
                        break;
                    case NPCTraitType.Glutton:
                        foodCost += 1;
                        break;
                    case NPCTraitType.Charitable:
                        goldCost = Math.Max(1, goldCost - 1);
                        break;
                    case NPCTraitType.Nibbler:
                        foodCost = Math.Max(1, foodCost - 1);
                        break;
                }
            }

            // Add the calculated costs
            UpkeepCost.Add(new ResourceCost { ResourceType = ResourceType.Gold, Amount = goldCost });
            UpkeepCost.Add(new ResourceCost { ResourceType = ResourceType.Food, Amount = foodCost });
        }

        // Add experience to a specific skill
        public bool AddSkillExperience(string skillName, int amount)
        {
            // Check if NPC is at max level (sum of all skill levels >= 10)
            if (GetTotalSkillLevels() >= 10)
            {
                return false;
            }

            var skill = Skills.Find(s => s.Name == skillName);
            if (skill != null)
            {
                // A skill maxes out at level 5, independent of the total cap
                if (skill.Level >= 5)
                    return false;

                skill.Experience += Services.TraitService.ModifyExperienceGain(this, amount);
                
                // Check if skill should level up
                int requiredXP = (skill.Level + 1) * 100;
                if (skill.Experience >= requiredXP)
                {
                    // Keep a percentage of XP based on specialization
                    int keptXP = (int)(skill.Experience * skill.Specialization);
                    skill.Level++;
                    skill.Experience = keptXP;
                    return true; // Skill leveled up
                }
            }
            return false; // No level up
        }

        // Get total of all skill levels
        public int GetTotalSkillLevels()
        {
            return Skills.Sum(s => s.Level);
        }

        // Learn an advanced skill
        public bool LearnAdvancedSkill(string skillName)
        {
            // Check if NPC already has this skill
            var existingSkill = Skills.Find(s => s.Name == skillName);
            if (existingSkill != null)
            {
                return false; // Already has this skill
            }

            // Add new advanced skill
            Skills.Add(new Skill 
            { 
                Name = skillName, 
                Level = 1, 
                Description = "Newly acquired advanced skill",
                Type = SkillType.Advanced,
                IsLearned = true,
                Experience = 0
            });
            
            return true;
        }

        // Returns true if this NPC died from sickness or injuries this week.
        public bool UpdateHealthState()
        {
            if (!IsAlive) return true;

            bool hadStates = States.Any();
            bool died = false;

            foreach (var state in States.ToList())
            {
                if (state.Type == NPCStateType.Sick)
                {
                    if (Random.Shared.Next(100) < Services.TraitService.SicknessDeathChance(this))
                    {
                        died = true;
                        States.Clear();
                        break;
                    }
                    if (Random.Shared.Next(100) < Services.TraitService.RecoveryThreshold(this, 20))
                        States.Remove(state);
                }
                else if (state.Type == NPCStateType.LightlyInjured)
                {
                    if (Random.Shared.Next(100) < Services.TraitService.RecoveryThreshold(this, 20))
                        States.Remove(state);
                }
                else if (state.Type == NPCStateType.GravelyInjured)
                {
                    int roll = Random.Shared.Next(100);
                    int recovers = Services.TraitService.RecoveryThreshold(this, 10);
                    int dies = Services.TraitService.DeathThreshold(this, recovers, 5);
                    if (roll < recovers)
                    {
                        States.Remove(state);
                    }
                    else if (roll < dies)
                    {
                        died = true;
                        States.Clear();
                        break;
                    }
                }
            }

            if (died)
            {
                IsAlive = false;
                return true;
            }

            if (hadStates != States.Any())
                UpdateStatus();

            return false;
        }

        // Add a health state
        public void AddHealthState(NPCStateType stateType)
        {
            if (!IsAlive) return;

            // Don't add duplicate states
            if (!States.Any(s => s.Type == stateType))
            {
                States.Add(new NPCState { Type = stateType });
                UpdateStatus(); // Update status when health state changes
            }
        }

        // Remove a health state
        public void RemoveHealthState(NPCStateType stateType)
        {
            if (States.RemoveAll(s => s.Type == stateType) > 0)
            {
                UpdateStatus();
            }
        }

        // Add a trait
        public void AddTrait(NPCTrait trait)
        {
            if (!Traits.Any(t => t.Type == trait.Type))
            {
                Traits.Add(trait);
            }
        }

        // Generate a random name for the NPC
        private string GenerateRandomName()
        {
            try
            {
                // Load names from JSON file
                string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "Names.json");
                if (!File.Exists(jsonPath))
                {
                    // Fallback to simple names if file doesn't exist
                    return GenerateFallbackName();
                }

                string json = File.ReadAllText(jsonPath);
                var nameData = JsonSerializer.Deserialize<NameData>(json);
                
                if (nameData == null || nameData.MaleNames == null || nameData.FemaleNames == null || nameData.Surnames == null)
                {
                    return GenerateFallbackName();
                }

                Random random = new Random();
                
                string firstName = Gender == NPCGender.Male 
                    ? nameData.MaleNames[random.Next(nameData.MaleNames.Count)] 
                    : nameData.FemaleNames[random.Next(nameData.FemaleNames.Count)];
                    
                string lastName = nameData.Surnames[random.Next(nameData.Surnames.Count)];
                
                return $"{firstName} {lastName}";
            }
            catch (Exception)
            {
                // If anything goes wrong, use fallback names
                return GenerateFallbackName();
            }
        }

        // Fallback name generation if JSON file is unavailable
        private string GenerateFallbackName()
        {
            string[] maleNames = { "John", "William", "James", "Robert", "Michael", "Thomas", "David", "Richard", "Charles", "Joseph" };
            string[] femaleNames = { "Mary", "Patricia", "Jennifer", "Linda", "Elizabeth", "Barbara", "Susan", "Jessica", "Sarah", "Karen" };
            string[] surnames = { "Smith", "Johnson", "Williams", "Jones", "Brown", "Davis", "Miller", "Wilson", "Moore", "Taylor" };
            
            Random random = new Random();
            
            string firstName = Gender == NPCGender.Male 
                ? maleNames[random.Next(maleNames.Length)] 
                : femaleNames[random.Next(femaleNames.Length)];
                
            string lastName = surnames[random.Next(surnames.Length)];
            
            return $"{firstName} {lastName}";
        }

        // Update status based on health states
        public void UpdateStatus()
        {
            // If NPC has any health states, they are unavailable
            if (States.Any())
            {
                Status = NPCStatus.Unavailable;
                return;
            }

            // Otherwise, status is determined by assignment
            if (Assignment.Type == AssignmentType.Project)
            {
                Status = NPCStatus.ProjectAssigned;
            }
            else if (Assignment.Type == AssignmentType.Building)
            {
                Status = NPCStatus.BuildingAssigned;
            }
            else if (Assignment.Type == AssignmentType.Mission)
            {
                Status = NPCStatus.OnMission;
            }
            else
            {
                Status = NPCStatus.Available;
            }
        }

        // Hunger system helper methods
        public bool IsHungry() => HungerState == HungerStatus.Hungry || HungerState == HungerStatus.Starving;
        
        public bool IsStarving() => HungerState == HungerStatus.Starving;
        
        public decimal GetHungerProductionMultiplier()
        {
            return HungerState switch
            {
                HungerStatus.Hungry => 0.5m,    // Base production halved
                HungerStatus.Starving => 0.0m,  // No base production
                _ => 1.0m                        // Normal production
            };
        }
        
        public decimal GetHungerSkillMultiplier()
        {
            return HungerState switch
            {
                HungerStatus.Starving => 0.5m,  // Skill bonuses halved when starving
                _ => 1.0m                        // Normal skill bonuses
            };
        }
        
        public bool CanGainXP() => HungerState != HungerStatus.Starving;
    }

    public enum NPCType
    {
        Peasant,
        Laborer,
        Farmer,
        Militia,
        Scout,
        Artisan,
        Scholar,
        Merchant,
        Administrator
    }

    public enum NPCGender
    {
        Male,
        Female
    }

    public class Bio
    {
        public string Text { get; set; } = string.Empty;
        public bool IsCustom { get; set; } = false;
        public Dictionary<string, int> SectionIndices { get; set; } = new Dictionary<string, int>();

        public Bio()
        {
            // Initialize with default indices
            SectionIndices["Background"] = 0;
            SectionIndices["Personality"] = 0;
            SectionIndices["Appearance"] = 0;
            SectionIndices["Motivation"] = 0;
            SectionIndices["Quirk"] = 0;
            SectionIndices["Secret"] = 0;
        }

        public void SetAsCustom(string customText)
        {
            Text = customText;
            IsCustom = true;
            // Clear section indices when setting custom text
            foreach (var key in SectionIndices.Keys.ToList())
            {
                SectionIndices[key] = 0;
            }
        }

        public void SetAsGenerated(string generatedText, Dictionary<string, int> indices)
        {
            Text = generatedText;
            IsCustom = false;
            SectionIndices = new Dictionary<string, int>(indices);
        }

        public void GenerateFromService(Services.BioGeneratorService bioGenerator, NPC npc)
        {
            // Generate bio text with matching indices
            string generatedText = bioGenerator.GenerateBioWithIndices(npc, out Dictionary<string, int> actualIndices);
            SetAsGenerated(generatedText, actualIndices);
        }
    }

    public enum BasicSkill
    {
        Labor,
        Survival,
        Construction,
        Farming,
        Combat,
        Perception,
        Crafting,
        Research,
        Lore,
        Trade
    }

    public enum AdvancedSkill
    {
        Stoneworking,
        Mining,
        Medicine,
        Alchemy,
        Jewelcrafting,
        Smithing,
        Arcana,
        Faith,
        Connections,
        Administration
    }

    public enum SkillType
    {
        Basic,
        Advanced
    }

    public class Skill
    {
        public string Name { get; set; } = string.Empty;
        public int Level { get; set; } = 0; // 0-5
        public string Description { get; set; } = string.Empty;
        public SkillType Type { get; set; } = SkillType.Basic;
        public bool IsLearned { get; set; } = false; // For advanced skills
        public int Experience { get; set; } = 0;
        public float Specialization { get; set; } = 0f; // 0-1, percentage of XP kept on level up
    }

    public enum NPCStateType
    {
        Sick,
        LightlyInjured,
        GravelyInjured
    }

    public class NPCState
    {
        public NPCStateType Type { get; set; }
        public DateTime StartDate { get; set; } = DateTime.Now;
    }

    public enum NPCTraitType
    {
        Frail,
        Hardy,
        QuickLearner,
        SlowLearner,
        Strong,
        Weak,
        Charismatic,
        Shy,
        Expensive,
        Glutton,
        Charitable,
        Nibbler
    }

    public class NPCTrait
    {
        public NPCTraitType Type { get; set; }
        public string Description { get; set; } = string.Empty;

        public string GetDescription()
        {
            return Type switch
            {
                NPCTraitType.Expensive => "Requires higher wages (+1 gold upkeep)",
                NPCTraitType.Glutton => "Eats more than usual (+1 food upkeep)",
                NPCTraitType.Charitable => "Willing to work for less (-1 gold upkeep)",
                NPCTraitType.Nibbler => "Eats less than usual (-1 food upkeep)",
                NPCTraitType.Frail => "Takes worse raid wounds and recovers more slowly",
                NPCTraitType.Hardy => "Takes lighter raid wounds and recovers more quickly",
                NPCTraitType.QuickLearner => "Gains skill experience 50% faster",
                NPCTraitType.SlowLearner => "Gains skill experience 50% slower",
                NPCTraitType.Strong => "+1 construction point, +25% output from physical skills",
                NPCTraitType.Weak => "-1 construction point, -25% output from physical skills",
                NPCTraitType.Charismatic => "Counts as +1 Trade skill on trade projects",
                NPCTraitType.Shy => "Counts as -1 Trade skill on trade projects",
                _ => Description
            };
        }
    }

    public class NPCAssignment
    {
        public AssignmentType Type { get; set; } = AssignmentType.Unassigned;
        public string TargetId { get; set; } = string.Empty; // Building or Mission ID
        public string TargetName { get; set; } = string.Empty;
    }

    public enum AssignmentType
    {
        Unassigned,
        Building,
        Mission,
        Project
    }

    public enum NPCStatus
    {
        Available,        // NPC is available for assignment
        BuildingAssigned, // NPC is assigned to a building (not on a project)
        ProjectAssigned,  // NPC is assigned to a project within a building
        Training,         // NPC is in training
        OnMission,        // NPC is on a mission
        Unavailable       // NPC is unavailable due to health conditions
    }

public enum HungerStatus
{
    WellFed,          // Default state - no hunger effects  
    Hungry,           // Base production halved, full skill bonuses, normal XP
    Starving          // No base production, skill bonuses halved, no XP gain
}

public enum RationLevel
{
    Full = 0,
    Half = 1,
    None = 2
}

public enum MoraleStatus
{
    Critical,    // 0-20: Very low morale, high abandonment risk
    Poor,        // 21-40: Low morale, reduced production chances
    Fair,        // 41-60: Average morale, normal production
    Good,        // 61-80: High morale, production boost chances
    Excellent    // 81-100: Very high morale, frequent production boosts
}

public class TemporaryMoraleEffect
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "";
    public int MoraleBonus { get; set; } = 0;
        public int DurationWeeks { get; set; } = 1;
        public string Description { get; set; } = "";
        public DateTime CreatedWeek { get; set; } = DateTime.Now;
        /// <summary>How much current morale actually moved when this effect was added, after clamping.</summary>
        public int AppliedDelta { get; set; }
}

    // Class to hold name data from JSON file
    public class NameData
    {
        [JsonPropertyName("maleNames")]
        public List<string> MaleNames { get; set; } = new List<string>();
        
        [JsonPropertyName("femaleNames")]
        public List<string> FemaleNames { get; set; } = new List<string>();
        
        [JsonPropertyName("surnames")]
        public List<string> Surnames { get; set; } = new List<string>();
    }
} 