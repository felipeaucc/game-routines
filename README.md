<div align="center">

<img src="assets/icons/game-routines.svg" width="112" height="112" alt="">

# Game Routines

Game Routines is a Playnite extension for managing recurring and long-term game activities with routines, checklists, reset schedules, and reminders.

[<img src="assets/icons/install.svg" width="16" height="16" align="absmiddle" alt=""> Install](#installation) · [<img src="assets/icons/guide.svg" width="16" height="16" align="absmiddle" alt=""> Getting&nbsp;started](#getting-started) · [<img src="assets/icons/history.svg" width="16" height="16" align="absmiddle" alt=""> Changelog](CHANGELOG.md)

</div>

Game Routines works with Playnite's Default theme. No third-party theme is required, although some themes can show optional Game Routines controls directly in the game view.

All screenshots were taken using the [FusionX](https://github.com/sakasakiking/FusionX) theme.

## Features

- Track games from Playnite's game context menu or the extension settings.
- Create and order multiple named routines for each game.
- Maintain an ordered checklist and **COMPLETE** / **INCOMPLETE** state for each routine.
- Automatically reset routine checklists on a set schedule: **Never**, **Daily**, **Weekly**, **Biweekly**, **Monthly**, or **Yearly**.
- Automatically derive a routine's state from its checklist.
- Choose which routines count toward the game's overall task status.
- Configure an independent game-level **Custom Reminder**, including daily reminders during an annual event.
- Receive persistent notifications through Playnite's internal notification system.
- Open checklists in separate pop-out windows while continuing to use Playnite.
- Use context-menu actions to open, complete, reset, and configure tracked tasks.
- Optionally have Game Routines automatically add or remove a `Tasks Available!` tag based on a game's overall task status.
- Some themes can show optional Game Routines controls directly in the game view.

## How it works

Each tracked game can have multiple routines, each with its own name, order, checklist, status, and reset settings. For example, a daily checklist and a yearly event checklist can coexist in the same game.

A routine can either count toward the game's overall task status or be excluded from it:

- No participating routines means the overall state is **COMPLETE**.
- If all participating routines are **COMPLETE**, the overall state is **COMPLETE**.
- If any participating routine is **INCOMPLETE**, the overall state is **INCOMPLETE**.

This setting keeps optional or long-term routines from affecting the game's main task status unless you want them to.

![Game and routine configuration in Game Routines settings](assets/screenshots/01-settings.png)

If automatic `Tasks Available!` tag management is enabled, the tag is added whenever a game's overall status is incomplete and removed once everything is complete. You can use the tag to filter your library and quickly find games that still have tasks left to do.

## Checklist reset schedules

- **Never** leaves the checklist unchanged until you update or reset it manually.
- **Daily** resets at the chosen local time each day.
- **Weekly** resets on the chosen day and local time each week.
- **Biweekly** resets once every two weeks. The **Start date** defines the 14-day cycle, and the checklist resets every 14 days from that date at the chosen local time.
- **Monthly** resets on the selected day of each month. If that day is missing, the reset falls on the last day of the month. A schedule for the 31st returns to the 31st in March.
- **Yearly** resets on the selected month and day. February 29 falls on February 28 in non-leap years.

All schedules use local time. New or changed schedules start with the next occurrence after you save. If Playnite was closed, Game Routines processes only the latest missed reset for each routine at startup.

## Checklists and task status

Checklist items can be added, edited, ordered, checked, unchecked, and reset independently for every routine.

When automatic completion from checklist is enabled for a routine:

- all checklist items checked = **COMPLETE**;
- any unchecked item = **INCOMPLETE**; and
- an empty checklist = **COMPLETE**.

The checklist controls that routine's state while automatic completion is enabled.

Right-click a tracked game and choose **Game Routines** > **Open Checklist**. Use **Manage Checklist** on a routine to edit its items and reset schedule. You can keep these windows open while using Playnite.

![Game Routines checklist management window](assets/screenshots/02-manage-checklist.png)

## Custom Reminders

Each game has one **Custom Reminder** with its own title, message, and local time. It only creates a notification. It does not reset checklists or change routine status.

Choose **Daily**, **Weekly**, **Biweekly**, **Monthly**, or **Yearly**. The same calendar rules apply as for checklist resets, including the 14-day cycle from the **Biweekly** start date and the last-day adjustment for shorter months.

For a **Yearly** reminder, leave **Remind daily for** at **1** for one notification per year. Choose up to **365** days for an annual event. The start date counts as day one, even when the event continues into the next year. For example, choose June 1 and 60 days to receive a reminder every day from June 1 through July 30.

When you reopen Playnite, only the latest missed reminder is due. For a multi-day event, you receive it only while the event is still active. Enabling a reminder starts with the next scheduled time.

## Notifications

Game Routines uses Playnite's internal notification system instead of external Windows notifications. Its notification records are saved so pending Game Routines notifications remain available even after a Playnite restart.

If Game Routines cannot read or save `pending-notifications.json`, it keeps new notifications in its settings and retries automatically. New notifications appear once the file is available again. Checklists still reset on schedule. If the file is damaged, back it up before restoring a valid copy with Playnite closed.

If the settings file is unreadable or comes from a newer version, Game Routines leaves it untouched and stops loading. Check file access, install a compatible version or restore a valid settings backup before restarting Playnite.

## Theme compatibility

Game Routines works with Playnite's standard Default theme. No third-party theme is required.

With the Default theme, you can use Game Routines through its settings, context-menu actions, checklist windows, reminders, and notifications. The Default theme does not include the optional embedded **Checklists** tab, embedded state controls, or incomplete cover indicator. Those extra controls are optional and are not needed to use Game Routines.

Some themes can show optional Game Routines controls directly in the game view. [FusionX](https://github.com/sakasakiking/FusionX) 2.1.1 was used as the reference integration during development.

Official FusionX does not currently include the Game Routines controls. Upstream support has been proposed in [FusionX pull request #105](https://github.com/sakasakiking/FusionX/pull/105).

FusionX 2.1.1 users can also install the integration manually. See the [FusionX 2.1.1 integration instructions](Integrations/FusionX/2.1.1/) for installation, backup, and restore steps.

### Optional theme-integration example

The screenshots below show the optional controls in the modified FusionX setup used during Game Routines development. These controls are not included in the official theme and are not required to use Game Routines.

![Optional embedded Game Routines Checklists tab in FusionX](assets/screenshots/03-fusionx-checklists.png)

![Optional tasks completion toggle and incomplete-state cover indicator in FusionX](assets/screenshots/04-fusionx-tasks-indicator.png)

## Installation

### Playnite Add-on Browser

Game Routines is available through Playnite's Add-on Browser. Search for Game Routines under Generic add-ons and install it directly from Playnite.

### Manual installation

1. Download the `.pext` file from the [latest Game Routines release](https://github.com/felipeaucc/game-routines/releases/latest).
2. Open it with Playnite.
3. Restart Playnite if requested.

The `.pext` installs Game Routines only. It does not require or modify a third-party theme.

## Updating

Updates are delivered through Playnite's normal add-on update flow. You can also update manually by downloading the latest `.pext` from GitHub Releases.

## Getting started

1. Install Game Routines and restart Playnite if requested.
2. Select a game and choose **Game Routines > Start Tracking This Game** from its context menu, or use **Add game** in the Game Routines settings page.
3. Configure one or more routines and arrange their order.
4. Add checklist items if desired.
5. Choose the checklist reset schedule, whether the routine counts toward overall task status, and whether its checklist controls automatic completion.
6. Optionally enable and configure the game-level **Custom Reminder**.
7. Use **Game Routines > Open Checklist** from the game context menu when a separate checklist window is useful.

![Game Routines commands in Playnite's game context menu](assets/screenshots/05-context-menu.png)

## Theme developer integration

Game Routines exposes three custom UI elements that Playnite Desktop themes can host: the multi-routine checklist, overall-state toggle, and incomplete-state indicator. See [Theme integration](THEME_INTEGRATION.md) for the registered source and element names, hosting guidance, and behavior expectations.

The files under [`Integrations/FusionX/2.1.1/`](Integrations/FusionX/2.1.1/) provide the tested FusionX 2.1.1 integration, including manual installation instructions for users and reference material for theme developers.

## Development and source

Source code, issue tracking, and development history are hosted in this repository. Contributions and bug reports are welcome.
