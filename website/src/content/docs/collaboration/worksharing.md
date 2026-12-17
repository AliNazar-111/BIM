---
title: "Worksharing"
description: "Share a project, borrow what you change, synchronise, worksets and editing requests."
sidebar:
  order: 1
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

Share a project, borrow what you change, synchronise, worksets and editing requests. 7 tasks on this page. Pick one from the list on the right, or search with **Ctrl+K**.

## Share a project

Collaborate → **Worksharing**: the project saved as the central model where the team can reach it – a shared folder – with its worksets made: **Workset1** for what is drawn, **Shared Levels and Grids** (its gridlines put there), **Project Standards** and **Views**. A local copy is made for you beside it and opened: you work there.

Whoever opens the central gets a local copy of their own, "(central)_(user).bimx", in their own folder; opening a local copy again goes on with it.

## Borrowing

In a shared project every edit borrows what it changes – the walls dragged, and what moves with them – recorded beside the central, so the others see it at once. What someone else has borrowed, or a workset they have made theirs, cannot be changed: the edit is refused and taken back, and the status bar says whose it is.

Something changed in the central since your copy was brought up to it cannot be changed until you **Reload Latest**. With the central model out of reach – its drive or folder gone – the edit is not made and the status bar says so; it is never borrowed against an empty central made again where it was. Someone else synchronising holds an edit three seconds at most before it is refused.

A sharing record beside the central that cannot be read – damaged, or half written by a file-syncing program – is said once on the status bar, with the file and the line, and nothing is borrowed, synchronised or let go against it, nor is it ever made again empty; the Worksets and Editing Requests windows say it, with who has each workset not known rather than nobody. Put back, the status bar says the central can be reached again.

## Synchronize with Central

Collaborate → **Synchronize**, with a comment for the others: what you have changed goes into the central model, everyone else's comes back into your copy, and – ticked – what you borrowed is let go. The central's issue goes up by one, and its history keeps who, when and what they said. Where something nobody owns – a schedule, a sheet's settings – was changed both in your copy and in the central, the central's is kept and the status bar says where.

A central model saved by a newer version of BIMDesigner, with things this one does not know, is not synchronised or reloaded from – merged here, they would be taken out of it – and the message says to update first.

## Reload Latest

Collaborate → **Reload Latest**: everyone else's changes brought into your copy, yours kept and not sent. Every few seconds the central is looked at, and when someone has synchronised the status bar says who and what they said.

## Worksets

Collaborate → **Worksets**: each workset with how many elements are on it and who has it – made, renamed, made the active one new elements go on (also on the ribbon), **Make Editable** to have everything on it yours until you let it go, shown or hidden in the view open, or visible by default in every view. An element's **Workset** is picked in its Properties.

## Editing requests

Collaborate → **Editing Requests**: select what you want to change and **Ask for Selected** – or **Ask For It** in Worksets for a whole workset – and whoever has it is told; they **Grant** (it is yours) or **Deny**, and you are told. What they have changed and not yet sent is not given away until they synchronise. **Relinquish All Mine** lets go of everything you hold without synchronising, where you have changed none of it.

## Worksharing display

Collaborate → **Worksharing display**: every view – plans, 3D, sheets – coloured by **who has each element** (yours green, each other person their own colour) or by **each element's workset**
