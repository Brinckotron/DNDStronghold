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

                // Older saves predate skills that have since been added
                if (_currentStronghold != null)
                {
                    _currentStronghold.TradeRoutes ??= new List<TradeRoute>();
                    _currentStronghold.TradeMarketEvents ??= new List<TradeMarketEvent>();
                    _currentStronghold.EnsureCombatDefaults();
                    TradeService.ReconcileOccupancy(_currentStronghold);
                    foreach (var npc in _currentStronghold.NPCs)
                    {
                        npc.EnsureSkillsInitialized();
                    }
                }
                
                // Notify listeners that the game state has changed
                OnGameStateChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading game: {ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
} 