using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Commands;
using DNDStrongholdApp.Forms;
using System.Linq;

namespace DNDStrongholdApp.Services
{
    public partial class GameStateService
    {
        // Bump when the save format or the meaning of saved data changes.
        public const int CurrentSaveVersion = 1;

        // Save game to file
        public void SaveGame(string filePath)
        {
            var command = new SaveGameCommand(this, filePath);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by SaveGameCommand
        internal void ExecuteSaveGame(string filePath)
        {
            try
            {
                _currentStronghold.SaveVersion = CurrentSaveVersion;
                string json = JsonSerializer.Serialize(_currentStronghold, new JsonSerializerOptions
                {
                    WriteIndented = true
                });
                
                File.WriteAllText(filePath, json);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving game: {ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Load game from file
        public void LoadGame(string filePath)
        {
            var command = new LoadGameCommand(this, filePath);
            _commandInvoker.ExecuteCommand(command);
        }

        // Internal method called by LoadGameCommand
        internal void ExecuteLoadGame(string filePath)
        {
            try
            {
                string json = File.ReadAllText(filePath);
                _currentStronghold = JsonSerializer.Deserialize<Stronghold>(json);

                if (_currentStronghold != null)
                {
                    int saveVersion = _currentStronghold.SaveVersion;
                    if (saveVersion > CurrentSaveVersion)
                    {
                        MessageBox.Show(
                            $"This save was made by a newer version of the app (save version {saveVersion}; this app understands up to {CurrentSaveVersion}). It will load, but data it contains may be lost if you save over it.",
                            "Newer Save",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }

                    MigrateSave(_currentStronghold, saveVersion);
                    _currentStronghold.SaveVersion = CurrentSaveVersion;
                }
                
                // Notify listeners that the game state has changed
                OnGameStateChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading game: {ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // Brings a loaded save up to the current version. All old-format fix-ups
        // belong here so a format change has exactly one place to migrate.
        private void MigrateSave(Stronghold stronghold, int fromVersion)
        {
            if (fromVersion < 1)
            {
                // Saves from before versioning: lists added later are absent
                stronghold.TradeRoutes ??= new List<TradeRoute>();
                stronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
            }

            // Defensive fix-ups that are safe on any save
            stronghold.EnsureCombatDefaults();
            TradeService.ReconcileOccupancy(stronghold);
            foreach (var npc in stronghold.NPCs)
            {
                npc.EnsureSkillsInitialized();
            }
        }
    }
} 