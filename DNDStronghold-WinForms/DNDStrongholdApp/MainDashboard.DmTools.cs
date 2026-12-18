using System;
using System.Drawing;
using System.Windows.Forms;
using DNDStrongholdApp.Models;
using DNDStrongholdApp.Services;
using DNDStrongholdApp.Commands;
using System.Linq;
using DNDStrongholdApp.Forms;
using System.IO;
using System.Text.Json;

namespace DNDStrongholdApp;

public partial class MainDashboard
{
    private void TriggerRaidItem_Click(object? sender, EventArgs e)
    {
        _stronghold.EnsureCombatDefaults();
        if (_stronghold.EnemyFactions.Count == 0)
        {
            MessageBox.Show("No enemy factions exist. Add one in Tools > Enemy Factions.",
                "Trigger Raid", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var picker = new TriggerRaidDialog(_stronghold);
        if (picker.ShowDialog(this) != DialogResult.OK || picker.Party == null)
            return;
        ShowRaid(picker.Party);
    }

    private void ShowStandingAdjustments()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new StandingAdjustmentsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowDmMorale()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new DmMoraleDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowMarketEvents()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new DmMarketEventsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void ShowEventDataEditor()
    {
        if (!_gameStateService.DMMode) return;
        using var editor = new EventDataEditor(_stronghold);
        editor.ShowDialog(this);
    }

    private void ShowStrongholdEvents()
    {
        if (!_gameStateService.DMMode || _stronghold == null) return;
        using var dialog = new StrongholdEventsDialog(_gameStateService);
        dialog.ShowDialog(this);
    }

    private void CustomJournalEntryItem_Click(object? sender, EventArgs e)
    {
        if (!_gameStateService.DMMode) return;

        using var dialog = new CustomJournalEntryDialog();
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        var entry = _gameStateService.AddCustomJournalEntry(
            dialog.EntryTitle,
            dialog.EntryDescription,
            dialog.EntryImportance);

        MessageBox.Show(this,
            $"Journal entry recorded for Week {_stronghold.CurrentWeek}.",
            "Custom Journal Entry",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);

        if (_tabControl != null && _tabControl.TabPages.Count > 0)
            RefreshAllTabs();
        ShowJournalEntry(entry.Id);
    }

    private void UpdateDMButtonVisibility()
    {
        // NPCs tab buttons
        var editBioButton = FindControl<Button>(_tabControl.TabPages[2], "EditBioButton");
        if (editBioButton != null)
        {
            editBioButton.Visible = _gameStateService.DMMode;
        }
        
        var addNPCButton = FindControl<Button>(_tabControl.TabPages[2], "AddNPCButton");
        if (addNPCButton != null)
        {
            addNPCButton.Visible = _gameStateService.DMMode;
        }
        
        var editNPCButton = FindControl<Button>(_tabControl.TabPages[2], "EditNPCButton");
        if (editNPCButton != null)
        {
            editNPCButton.Visible = _gameStateService.DMMode;
        }
        
        var deleteNPCButton = FindControl<Button>(_tabControl.TabPages[2], "DeleteNPCButton");
        if (deleteNPCButton != null)
        {
            deleteNPCButton.Visible = _gameStateService.DMMode;
        }
        
        // Resources tab button
        var adjustResourceButton = FindControl<Button>(_tabControl.TabPages[3], "AdjustResourceButton");
        if (adjustResourceButton != null)
        {
            adjustResourceButton.Visible = _gameStateService.DMMode;
        }

        var addCustomJournalButton = FindControl<Button>(_tabControl.TabPages[TabIndexJournal], "AddCustomJournalButton");
        if (addCustomJournalButton != null)
            addCustomJournalButton.Visible = _gameStateService.DMMode;

        var editTradeRouteButton = FindControl<Button>(_tabControl.TabPages[4], "EditTradeRouteButton");
        if (editTradeRouteButton != null)
        {
            editTradeRouteButton.Visible = _gameStateService.DMMode;
        }

        var standingButton = FindControl<Button>(_tabControl.TabPages[3], "StandingAdjustmentsButton");
        if (standingButton != null)
            standingButton.Visible = _gameStateService.DMMode;

        var manageEventsButton = FindControl<Button>(_tabControl.TabPages[4], "ManageMarketEventsButton");
        if (manageEventsButton != null)
            manageEventsButton.Visible = _gameStateService.DMMode;
        var eventsLayout = FindControl<TableLayoutPanel>(_tabControl.TabPages[4], "TradeEventsLayout");
        if (eventsLayout != null && eventsLayout.RowStyles.Count >= 2)
            eventsLayout.RowStyles[1].Height = _gameStateService.DMMode ? 40F : 0F;

        var moraleButton = FindControl<Button>(_tabControl.TabPages[0], "AdjustMoraleButton");
        if (moraleButton != null)
            moraleButton.Visible = _gameStateService.DMMode;
        var manageStack = FindControl<TableLayoutPanel>(_tabControl.TabPages[0], "StrongholdManageStack");
        if (manageStack != null && manageStack.RowStyles.Count >= 3)
            manageStack.RowStyles[2].Height = _gameStateService.DMMode ? 36F : 0F;

        UpdateDMToolMenuVisibility();
        if (!string.IsNullOrEmpty(_selectedJournalEntryId))
            ShowJournalDetail(_selectedJournalEntryId);
        if (_tabControl != null && _tabControl.TabPages.Count > TabIndexWeeklyReport)
        {
            var turnJournal = FindControl<ListView>(_tabControl.TabPages[TabIndexWeeklyReport], "WeeklyReportJournalList");
            if (turnJournal != null && turnJournal.SelectedItems.Count > 0)
                WeeklyReportJournalList_SelectedIndexChanged(turnJournal, EventArgs.Empty);
        }
    }

    private void UpdateDMToolMenuVisibility()
    {
        bool dm = _gameStateService.DMMode;
        foreach (var item in _dmToolMenuItems)
            item.Visible = dm;
    }
}
