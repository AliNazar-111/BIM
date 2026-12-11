using BIMDesigner.Core.Documents;
using BIMDesigner.Core.Elements;
using BIMDesigner.Core.Geometry;
using BIMDesigner.Core.Materials;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using BIMDesigner.Core.Sheets;
using BIMDesigner.Core.Views;

namespace BIMDesigner.Infrastructure.Serialization;

/// <summary>
/// What a project keeps about its data and its views beyond its elements: each element's phases
/// and design option, view filters and design option sets, each view's phase, phase filter,
/// filters and options shown, the project's own parameters and their values, and its classification.
/// </summary>
public static partial class ProjectFile
{
    private static FilterOverrideDto FilterUseDto(FilterOverride use) => new()
    {
        FilterId = use.FilterId, Visible = use.Visible, Colour = use.Colour?.ToString(), Halftone = use.Halftone
    };

    private static FilterOverride FilterUse(FilterOverrideDto saved) =>
        new(saved.FilterId, saved.Visible, string.IsNullOrWhiteSpace(saved.Colour) ? null : ParseColour(saved.Colour, new ColourRgb(0, 0, 0)), saved.Halftone);

    private static void WriteRound6(BimDocument document, ProjectFileDto dto)
    {
        var boxes = document.All<ScopeBox>().Select(box => new ScopeBoxDto
        {
            Id = box.Id, LevelId = box.LevelId, Name = box.Name, MinX = box.Region.MinX, MinY = box.Region.MinY, MaxX = box.Region.MaxX, MaxY = box.Region.MaxY,
            Height = box.Height, Comments = NullIfEmpty(box.Comments)
        }).ToList();
        if (boxes.Count > 0) dto.ScopeBoxes = boxes;

        foreach (var element in document.Elements.Where(element => element.PhaseCreated != DesignPhase.New || element.PhaseDemolished is not null))
            dto.ElementPhases.Add(new ElementPhaseDto { ElementId = element.Id, Created = element.PhaseCreated.ToString(), Demolished = element.PhaseDemolished?.ToString() });
        var worksets = document.Elements.Where(element => element.Workset != new BIMDesigner.Core.Architecture.Wall().Workset)
            .Select(element => new ElementWorksetDto { ElementId = element.Id, Workset = element.Workset }).ToList();
        if (worksets.Count > 0) dto.ElementWorksets = worksets;

        static string? Day(DateOnly? day) => day?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var assets = document.Elements.Where(element => !element.Asset.IsEmpty).Select(element => new ElementAssetDto
        {
            ElementId = element.Id, SerialNumber = NullIfEmpty(element.Asset.SerialNumber), BarCode = NullIfEmpty(element.Asset.BarCode),
            InstalledOn = Day(element.Asset.InstalledOn), WarrantyStart = Day(element.Asset.WarrantyStart)
        }).ToList();
        if (assets.Count > 0) dto.ElementAssets = assets;

        var handover = document.Handover;
        var ids = document.Elements.Select(element => element.Id).ToHashSet();
        if (handover.HandedOver is not null || handover.Let || handover.Flats || handover.Done.Count > 0)
            dto.Handover = new HandoverDto
            {
                HandedOver = Day(handover.HandedOver), Let = handover.Let, Flats = handover.Flats,
                Done = handover.Done.Where(record => ids.Contains(record.ElementId)).Select(record => new MaintenanceRecordDto
                {
                    Id = record.Id, ElementId = record.ElementId, TaskId = record.TaskId, On = Day(record.On)!, By = NullIfEmpty(record.By), Notes = NullIfEmpty(record.Notes)
                }).ToList()
            };

        dto.ParameterFilters = document.ParameterFilters.Select(filter => new ParameterFilterDto
        {
            Id = filter.Id, Name = filter.Name, MatchAny = filter.MatchAny,
            Categories = filter.Categories.Select(category => category.ToString()).OrderBy(name => name, StringComparer.Ordinal).ToList(),
            Rules = filter.Rules.Select(rule => new ScheduleFilterDto { Field = rule.Field, Comparison = rule.Comparison.ToString(), Value = rule.Value }).ToList()
        }).ToList();

        dto.DesignOptionSets = document.DesignOptionSets.Select(set => new DesignOptionSetDto
        {
            Id = set.Id, Name = set.Name,
            Options = set.Options.Select(option => new DesignOptionDto { Id = option.Id, Name = option.Name, IsPrimary = option.IsPrimary }).ToList()
        }).ToList();
        dto.DesignOptionMembers = document.Elements.Where(element => element.DesignOptionId is not null)
            .Select(element => new OptionMemberDto { ElementId = element.Id, OptionId = element.DesignOptionId!.Value }).ToList();

        // The views' phases, filters and options, on the entries the views already have - or new ones.
        ViewSettingsDto Entry(ViewReference view)
        {
            var entry = dto.ViewSettings.FirstOrDefault(saved => saved.Kind == view.Kind.ToString() && saved.TargetId == view.TargetId && saved.Index == view.Index);
            if (entry is null)
            {
                entry = new ViewSettingsDto { Kind = view.Kind.ToString(), TargetId = view.TargetId, Index = view.Index };
                dto.ViewSettings.Add(entry);
            }

            return entry;
        }

        var settings = document.ViewSettings;
        foreach (var (view, phase) in settings.Phased) Entry(view).Phase = phase.ToString();
        foreach (var (view, filter) in settings.PhaseFiltered) Entry(view).PhaseFilter = filter.ToString();
        foreach (var (view, uses) in settings.WithFilters) Entry(view).Filters = uses.Select(FilterUseDto).ToList();
        foreach (var (view, height) in settings.CutHeights) Entry(view).CutHeight = height;
        foreach (var (view, crop) in settings.Crops)
            Entry(view).Crop = new CropDto { MinX = crop.Region.MinX, MinY = crop.Region.MinY, MaxX = crop.Region.MaxX, MaxY = crop.Region.MaxY, Active = crop.Active, Shown = crop.Shown };
        foreach (var (view, box) in settings.ScopeBoxed) Entry(view).ScopeBox = box;
        foreach (var (view, set, option) in settings.OptionsShown)
        {
            var entry = Entry(view);
            entry.Options ??= new List<OptionChoiceDto>();
            entry.Options.Add(new OptionChoiceDto { Set = set, Option = option });
        }

        dto.ProjectParameters = document.ProjectParameters.Select(parameter => new ProjectParameterDto
        {
            Id = parameter.Id, Name = parameter.Name, DataType = parameter.DataType.ToString(), Binding = parameter.Binding.ToString(), Group = parameter.Group.ToString(),
            Categories = parameter.Categories.Select(category => category.ToString()).OrderBy(name => name, StringComparer.Ordinal).ToList(),
            Shared = parameter.Shared, SharedGroup = NullIfEmpty(parameter.SharedGroup), Description = NullIfEmpty(parameter.Description)
        }).ToList();

        // Only values of parameters the project still has: one deleted takes its values with it.
        // And which key each element has in each key schedule, kept as a value under the schedule's id.
        var known = document.ProjectParameters.Select(parameter => parameter.Id).Concat(document.Schedules.Where(schedule => schedule.IsKeySchedule).Select(schedule => schedule.Id)).ToHashSet();
        var owners = document.Elements.Select(element => (element.Id, element.ParameterValues))
            .Concat(document.ElementTypes.OrderBy(type => type.Id).Select(type => (type.Id, type.ParameterValues)));
        foreach (var (owner, values) in owners)
            foreach (var (parameter, value) in values.Where(entry => known.Contains(entry.Key)).OrderBy(entry => entry.Key))
                if (Value(owner, parameter, value) is { } saved) dto.ParameterValues.Add(saved);

        dto.Classification = new ClassificationDto
        {
            System = document.Classification.System, Edition = NullIfEmpty(document.Classification.Edition),
            Entries = document.Classification.Entries.Select(entry => new ClassificationEntryDto { Code = entry.Code, Title = entry.Title }).ToList()
        };
    }

    private static ParameterValueDto? Value(Guid owner, Guid parameter, object? value) => value switch
    {
        null => null,
        string text => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Text", Text = text },
        bool flag => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Flag", Flag = flag },
        int whole => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Integer", Number = whole },
        decimal money => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Money", Number = (double)money },
        double number => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Number", Number = number },
        _ => new ParameterValueDto { OwnerId = owner, ParameterId = parameter, Kind = "Text", Text = value.ToString() }
    };

    private static void ReadRound6(ProjectFileDto dto, BimDocument document)
    {
        // Scope boxes first: elements, whose phases, worksets and parameters follow.
        foreach (var saved in dto.ScopeBoxes ?? new List<ScopeBoxDto>())
        {
            var region = new BoundingBox2D(saved.MinX, saved.MinY, saved.MaxX, saved.MaxY);
            if (!new[] { saved.MinX, saved.MinY, saved.MaxX, saved.MaxY }.All(double.IsFinite) || region.Width < 1 || region.Height < 1) continue;
            if (document.FindLevel(saved.LevelId) is null || document.FindElement(saved.Id) is not null) continue;
            document.Add(new ScopeBox
            {
                Id = saved.Id, LevelId = saved.LevelId, Name = string.IsNullOrWhiteSpace(saved.Name) ? "Scope Box" : saved.Name, Region = region,
                Height = double.IsFinite(saved.Height) ? Math.Max(saved.Height, ScopeBoxes.LeastHeight) : ScopeBoxes.LeastHeight, Comments = saved.Comments ?? string.Empty
            });
        }

        foreach (var saved in dto.ElementPhases ?? new List<ElementPhaseDto>())
            if (document.FindElement(saved.ElementId) is { } element)
            {
                element.PhaseCreated = ParseEnum(saved.Created, DesignPhase.New);
                element.PhaseDemolished = saved.Demolished is { } gone && Enum.TryParse<DesignPhase>(gone, out var phase) ? phase : null;
            }

        foreach (var saved in dto.ElementWorksets ?? new List<ElementWorksetDto>())
            if (document.FindElement(saved.ElementId) is { } element && !string.IsNullOrWhiteSpace(saved.Workset))
                element.Workset = saved.Workset;

        static DateOnly? Day(string? text) =>
            DateOnly.TryParseExact(text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) ? day : null;
        foreach (var saved in dto.ElementAssets ?? new List<ElementAssetDto>())
            if (document.FindElement(saved.ElementId) is { } element)
                element.Asset = new BIMDesigner.Core.Handover.AssetRecord(saved.SerialNumber ?? string.Empty, saved.BarCode ?? string.Empty, Day(saved.InstalledOn), Day(saved.WarrantyStart));

        if (dto.Handover is { } handover)
        {
            document.Handover.HandedOver = Day(handover.HandedOver);
            document.Handover.Let = handover.Let;
            document.Handover.Flats = handover.Flats;
            document.Handover.Done.Clear();
            foreach (var record in handover.Done ?? new List<MaintenanceRecordDto>())
                if (Day(record.On) is { } on && document.FindElement(record.ElementId) is not null && !string.IsNullOrWhiteSpace(record.TaskId))
                    document.Handover.Done.Add(new BIMDesigner.Core.Handover.MaintenanceRecord(record.Id == Guid.Empty ? Guid.NewGuid() : record.Id, record.ElementId,
                        record.TaskId, on, record.By ?? string.Empty, record.Notes ?? string.Empty));
        }

        static IEnumerable<BuiltInCategory> Categories(IEnumerable<string>? names) =>
            (names ?? Enumerable.Empty<string>()).Select(name => Enum.TryParse<BuiltInCategory>(name, out var category) ? category : (BuiltInCategory?)null)
                .OfType<BuiltInCategory>();

        foreach (var saved in dto.ParameterFilters ?? new List<ParameterFilterDto>())
        {
            var filter = new ParameterFilter { Id = saved.Id, Name = saved.Name ?? "Filter", MatchAny = saved.MatchAny };
            filter.Categories.UnionWith(Categories(saved.Categories));
            filter.Rules.AddRange((saved.Rules ?? new List<ScheduleFilterDto>()).Select(rule =>
                new ScheduleFilter(rule.Field ?? string.Empty, ParseEnum(rule.Comparison, ScheduleOperator.Equals), rule.Value ?? string.Empty)));
            document.ParameterFilters.Add(filter);
        }

        foreach (var saved in dto.DesignOptionSets ?? new List<DesignOptionSetDto>())
        {
            var set = new DesignOptionSet { Id = saved.Id, Name = saved.Name ?? "Option Set" };
            set.Options.AddRange((saved.Options ?? new List<DesignOptionDto>()).Select(option => new DesignOption { Id = option.Id, Name = option.Name ?? "Option", IsPrimary = option.IsPrimary }));
            if (set.Options.Count > 0 && !set.Options.Any(option => option.IsPrimary)) set.Options[0].IsPrimary = true;
            document.DesignOptionSets.Add(set);
        }

        foreach (var member in dto.DesignOptionMembers ?? new List<OptionMemberDto>())
            if (document.FindElement(member.ElementId) is { } element) element.DesignOptionId = member.OptionId;

        foreach (var saved in dto.ViewSettings)
        {
            var view = new ViewReference(ParseEnum(saved.Kind, ViewKind.FloorPlan), saved.TargetId, string.Empty) { Index = saved.Index };
            if (saved.Phase is { } phase && Enum.TryParse<DesignPhase>(phase, out var designPhase)) document.ViewSettings.SetPhase(view, designPhase);
            if (saved.PhaseFilter is { } filter && Enum.TryParse<PhaseFilter>(filter, out var phaseFilter)) document.ViewSettings.SetPhaseFilter(view, phaseFilter);
            if (saved.Filters is { Count: > 0 } filters) document.ViewSettings.SetFilters(view, filters.Select(FilterUse));
            foreach (var choice in saved.Options ?? new List<OptionChoiceDto>()) document.ViewSettings.SetOptionShown(view, choice.Set, choice.Option);
            if (saved.CutHeight is { } cut && double.IsFinite(cut) && cut >= ViewRanges.Lowest) document.ViewSettings.SetCutHeight(view, cut);
            if (saved.Crop is { } crop && new BoundingBox2D(crop.MinX, crop.MinY, crop.MaxX, crop.MaxY) is var region && ViewCrops.Refusal(view, region) is null)
                document.ViewSettings.SetCrop(view, new ViewCrop(region, crop.Active, crop.Shown));
            if (saved.ScopeBox is { } box && document.FindElement(box) is ScopeBox) document.ViewSettings.SetScopeBox(view, box);
        }

        foreach (var saved in dto.ProjectParameters ?? new List<ProjectParameterDto>())
        {
            var parameter = new ProjectParameter
            {
                Id = saved.Id, Name = string.IsNullOrWhiteSpace(saved.Name) ? "Parameter" : saved.Name,
                DataType = ParseEnum(saved.DataType, ParameterDataType.Text), Binding = ParseEnum(saved.Binding, ParameterBinding.Instance),
                Group = ParseEnum(saved.Group, ParameterGroup.IdentityData), Shared = saved.Shared,
                SharedGroup = saved.SharedGroup ?? string.Empty, Description = saved.Description ?? string.Empty
            };
            parameter.Categories.UnionWith(Categories(saved.Categories));
            document.ProjectParameters.Add(parameter);
        }

        foreach (var saved in dto.ParameterValues ?? new List<ParameterValueDto>())
        {
            var values = document.FindElement(saved.OwnerId)?.ParameterValues
                         ?? document.ElementTypes.FirstOrDefault(type => type.Id == saved.OwnerId)?.ParameterValues;
            if (values is null) continue;
            values[saved.ParameterId] = saved.Kind switch
            {
                "Flag" => saved.Flag ?? false,
                "Integer" => (int)Math.Round(saved.Number ?? 0),
                "Money" => (decimal)(saved.Number ?? 0),
                "Number" => saved.Number ?? 0,
                _ => saved.Text ?? string.Empty
            };
        }

        // A file from before the classification was kept opens with the starter set.
        if (dto.Classification is null) document.Classification.CopyFrom(ClassificationTable.Starter());
        else
        {
            document.Classification.System = dto.Classification.System ?? "Uniclass 2015";
            document.Classification.Edition = dto.Classification.Edition ?? string.Empty;
            document.Classification.Entries.AddRange((dto.Classification.Entries ?? new List<ClassificationEntryDto>())
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Code)).Select(entry => new ClassificationEntry(entry.Code, entry.Title ?? string.Empty)));
        }
    }
}
