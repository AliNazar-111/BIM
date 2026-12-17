---
title: "The project file"
description: "What a .bimx file is, how it is read, and how undo works."
sidebar:
  order: 3
---
<!-- generated from README.md by scripts/import-readme.mjs. Delete this line to edit the page by hand. -->

:::note
This part is for people working on the app's code. To use the app, start at [Getting started](/getting-started/).
:::

Projects are saved as `.bimx`, which is JSON — diffable, greppable and fixable by hand
while the schema is still moving. `ProjectFile` translates through a DTO layer rather than
serialising the domain objects directly, so refactoring `Wall` cannot silently break every
saved project. `formatVersion` (4 since round 219) guards against a newer build's files being
misread: a build refuses a format above its own, and from format 4 on it also notices any field
it does not know - read once strictly, and only on failure walked against the DTO shapes to name
them ("walls[].glazingRatio"). Such a project opens saying so, asks before being saved over, and
is never merged into a central model. What opening could not bring back - things placed in the
model whose level, host or type had gone, a family shape that would not unpack - is said as it
opens, kind by kind, rather than found missing later. A value set to nought is written as nought,
and a number gone wrong ("NaN") is written rather than failing the save.

A family is saved on its own as a `.bfam`: the same JSON a project writes for its family, with its
material and a format number of its own, read by the same code so the two cannot drift apart. A
family loaded from one takes a new id, or the id of the family it replaces, so components placed
from it keep pointing at it; whether a file's family is the one a project has already is told by
comparing the two with their ids, dates and material ids left out.

Every edit goes through `UndoStack` as an `IUndoableCommand` storing only what it takes to
reverse itself. The stack also answers "are there unsaved changes?" by remembering how deep
it was at the last save, so undoing back to that point makes the project clean again.
