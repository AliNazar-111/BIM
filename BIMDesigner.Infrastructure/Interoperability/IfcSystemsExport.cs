using BIMDesigner.Core.Architecture;
using BIMDesigner.Core.Mep;
using BIMDesigner.Core.Parameters;
using BIMDesigner.Core.Schedules;
using Xbim.Ifc4.GeometricConstraintResource;
using Xbim.Ifc4.GeometryResource;
using Xbim.Ifc4.Interfaces;
using Xbim.Ifc4.MeasureResource;
using Xbim.Ifc4.Kernel;
using Xbim.Ifc4.ProductExtension;
using Xbim.Ifc4.SharedBldgServiceElements;

namespace BIMDesigner.Infrastructure.Interoperability;

public static partial class IfcExport
{
    private sealed partial class Exporter
    {
        /// <summary>
        /// The services as IFC4 has them. Each fitting's connectors as IfcDistributionPorts nested
        /// in it (IfcRelNests), placed in its frame with their axis pointing the way what is
        /// carried flows - out of it at a source, into it at a sink - and typed by what they carry.
        /// Each system as an IfcDistributionSystem of its kind serving the building
        /// (IfcRelServicesBuildings), its fittings assigned to it (IfcRelAssignsToGroup) and the
        /// equipment feeding it hosting it at its port (IfcRelAssignsToProduct); and each circuit as
        /// an IfcDistributionCircuit, aggregated into the power system of the consumer unit it is on.
        /// </summary>
        private void ExportSystems(IfcBuilding building)
        {
            var ports = new Dictionary<(Guid Component, SystemKind Kind, bool Feeds), IfcDistributionPort>();
            var placedPorts = new List<(BIMDesigner.Core.Geometry.Point3D At, IfcDistributionPort Port, Guid Owner)>();
            foreach (var component in _document.All<Component>())
            {
                if (!_products.TryGetValue(component.Id, out var product) || product is not IfcDistributionElement element) continue;
                var placed = Connectors.Placed(_document, component);
                if (placed.Count == 0) continue;

                var nested = new List<IfcDistributionPort>();
                for (var i = 0; i < placed.Count; i++)
                {
                    var port = Port(component, element, placed[i], i);
                    nested.Add(port);
                    placedPorts.Add((placed[i].At, port, component.Id));
                    ports.TryAdd((component.Id, placed[i].Connector.Kind, placed[i].Connector.Feeds), port);
                }

                New<IfcRelNests>(relation =>
                {
                    relation.GlobalId = PartId(component.Id, 0x9E, 0x51).ToIfc();
                    relation.RelatingObject = element;
                    relation.RelatedObjects.AddRange(nested);
                });
            }

            // The fittings where pipes and ducts meet (round 187), worked out once: each run stops where one takes it, and has its port there.
            var fittings = ServiceFittings.Of(_document);
            var trims = ServiceFittings.Trims(fittings);
            var runPorts = new Dictionary<(Guid Run, bool AtStart), IfcDistributionPort>();

            // The pipes: each a segment with a port at each end, joined port to port where they meet a fitting or each other.
            var segments = new Dictionary<Guid, IfcProduct>();
            foreach (var pipe in _document.All<Pipe>())
            {
                var trim = trims.GetValueOrDefault(pipe.Id);
                if (ExportPipe(pipe, trim) is not { } segment) continue;
                segments[pipe.Id] = segment;
                var (start, end) = ServiceFittings.Trimmed(pipe.Ends(_document), trim);
                var ends = new[] { (start, "Start", 0), (end, "End", 1) }.Select(entry =>
                {
                    var port = New<IfcDistributionPort>(each =>
                    {
                        each.GlobalId = PartId(pipe.Id, (byte)(0x70 + entry.Item3), 0xD1).ToIfc();
                        each.Name = entry.Item2;
                        each.FlowDirection = IfcFlowDirectionEnum.SOURCEANDSINK;
                        each.PredefinedType = IfcDistributionPortTypeEnum.PIPE;
                        each.SystemType = SystemType(pipe.Kind);
                        each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                        {
                            placement.PlacementRelTo = segment.ObjectPlacement;
                            placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                                axis.Location = Point3D(entry.Item1.X, entry.Item1.Y, entry.Item1.Z - (_document.FindLevel(pipe.LevelId)?.Elevation ?? 0)));
                        });
                    });
                    placedPorts.Add((entry.Item1, port, pipe.Id));
                    runPorts[(pipe.Id, entry.Item3 == 0)] = port;
                    return port;
                }).ToList();
                New<IfcRelNests>(relation =>
                {
                    relation.GlobalId = PartId(pipe.Id, 0x9E, 0x52).ToIfc();
                    relation.RelatingObject = segment;
                    relation.RelatedObjects.AddRange(ends);
                });
            }

            // The valves on the pipes, each an IfcValve on its pipe, in its pipe's system.
            var valves = new Dictionary<Guid, List<IfcProduct>>();
            foreach (var valve in _document.All<PipeValve>())
                if (_document.Find<Pipe>(valve.PipeId) is { } pipe && ExportValve(valve, pipe) is { } product && pipe.SystemId is { } systemId)
                    (valves.TryGetValue(systemId, out var list) ? list : valves[systemId] = new List<IfcProduct>()).Add(product);

            // The ducts likewise, each a segment with a port at each end - and a damper where one keeps a fire wall it passes through.
            var ducts = new HashSet<Guid>();
            // The cable trays, ladders, baskets, trunking and conduits (rounds 186, 245), each grouped below with the circuits it carries; the busways; and their fittings.
            var carriers = new Dictionary<Guid, IfcProduct>();
            var joints = CarrierFittings.Of(_document);
            var cuts = CarrierFittings.Trims(joints);
            foreach (var run in _document.Elements.OfType<ElectricalRun>())
                if (ExportElectrical(run, cuts.GetValueOrDefault(run.Id)) is { } carrier) carriers[run.Id] = carrier;
            var jointed = new Dictionary<Guid, List<IfcProduct>>();
            foreach (var joint in joints)
                if (ExportCarrierFitting(joint) is { } product)
                {
                    (jointed.TryGetValue(joint.Owner.Id, out var list) ? list : jointed[joint.Owner.Id] = new List<IfcProduct>()).Add(product);
                    if (LibraryClassification.FittingCode(_document, joint) is { } code) _fittingCodes.Add((code, joint.Id));
                }

            foreach (var duct in _document.All<Duct>())
            {
                var trim = trims.GetValueOrDefault(duct.Id);
                if (ExportDuct(duct, trim) is not { } segment) continue;
                segments[duct.Id] = segment;
                ducts.Add(duct.Id);
                var (start, end) = ServiceFittings.Trimmed(duct.Ends(_document), trim);
                var ends = new[] { (start, "Start", 0), (end, "End", 1) }.Select(entry =>
                {
                    var port = New<IfcDistributionPort>(each =>
                    {
                        each.GlobalId = PartId(duct.Id, (byte)(0x70 + entry.Item3), 0xD2).ToIfc();
                        each.Name = entry.Item2;
                        each.FlowDirection = IfcFlowDirectionEnum.SOURCEANDSINK;
                        each.PredefinedType = IfcDistributionPortTypeEnum.DUCT;
                        each.SystemType = SystemType(duct.Kind);
                        each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                        {
                            placement.PlacementRelTo = segment.ObjectPlacement;
                            placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                                axis.Location = Point3D(entry.Item1.X, entry.Item1.Y, entry.Item1.Z - (_document.FindLevel(duct.LevelId)?.Elevation ?? 0)));
                        });
                    });
                    placedPorts.Add((entry.Item1, port, duct.Id));
                    runPorts[(duct.Id, entry.Item3 == 0)] = port;
                    return port;
                }).ToList();
                New<IfcRelNests>(relation =>
                {
                    relation.GlobalId = PartId(duct.Id, 0x9E, 0x53).ToIfc();
                    relation.RelatingObject = segment;
                    relation.RelatedObjects.AddRange(ends);
                });

                if (duct.FireProtection is FireProtection.FireDamper or FireProtection.FireAndSmokeDamper)
                {
                    var index = 0;
                    foreach (var (wall, at) in DuctNetworks.Crossings(_document, duct).Where(crossing => _document.GetWallType(crossing.Wall)?.Separating == true))
                        ExportDamper(duct, at, Math.Max(_document.GetWallType(wall)?.Width ?? 100, 50), null, index++);
                    foreach (var (floor, at) in DuctNetworks.FloorCrossings(_document, duct))
                        ExportDamper(duct, at, 100, (floor.GetTopElevation(_document) + floor.GetBottomElevation(_document)) / 2 - (_document.FindLevel(duct.LevelId)?.Elevation ?? 0), index++);
                }
            }

            // Each fitting a pipe or duct fitting with a port at each of its ends, each joined to the port of the run that ends there.
            var joined = new HashSet<IfcDistributionPort>(ReferenceEqualityComparer.Instance);
            var junctions = new Dictionary<Guid, List<IfcProduct>>();
            foreach (var fitting in fittings)
            {
                if (ExportFitting(fitting) is not { } product) continue;
                var salt = (byte)(fitting.OwnerAtStart ? 0x60 : 0x61);
                var nested = new List<IfcDistributionPort>();
                for (var i = 0; i < fitting.Legs.Count; i++)
                {
                    var leg = fitting.Legs[i];
                    var at = leg.Port(fitting.At);
                    var own = New<IfcDistributionPort>(each =>
                    {
                        // Each end's ports in a range of their own: a run with a fitting at either end owns both (round 187: salt + 0x10 + i had the start's second port the end's first).
                        each.GlobalId = PartId(fitting.Owner.Id, (byte)((fitting.OwnerAtStart ? 0x10 : 0x40) + i), 0xF8).ToIfc();
                        each.Name = $"Port {i + 1}";
                        each.FlowDirection = IfcFlowDirectionEnum.SOURCEANDSINK;
                        each.PredefinedType = fitting.Ducted ? IfcDistributionPortTypeEnum.DUCT : IfcDistributionPortTypeEnum.PIPE;
                        each.SystemType = SystemType(fitting.Carries);
                        each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                        {
                            placement.PlacementRelTo = product.ObjectPlacement;
                            placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                            {
                                axis.Location = Point3D(at.X - fitting.At.X, at.Y - fitting.At.Y, at.Z - fitting.At.Z);
                                axis.Axis = Direction(leg.Away.X, leg.Away.Y, leg.Away.Z);
                                axis.RefDirection = Math.Abs(leg.Away.Z) > 0.9 ? Direction(1, 0, 0) : Direction(0, 0, 1);
                            });
                        });
                    });
                    nested.Add(own);
                    if (runPorts.TryGetValue((leg.Run.Id, leg.AtStart), out var end) && !joined.Contains(end))
                    {
                        joined.Add(end);
                        joined.Add(own);
                        New<IfcRelConnectsPorts>(relation =>
                        {
                            relation.RelatingPort = own;
                            relation.RelatedPort = end;
                        });
                    }
                }

                New<IfcRelNests>(relation =>
                {
                    relation.GlobalId = PartId(fitting.Owner.Id, salt, 0xF9).ToIfc();
                    relation.RelatingObject = product;
                    relation.RelatedObjects.AddRange(nested);
                });
                if (fitting.SystemId is { } id) (junctions.TryGetValue(id, out var list) ? list : junctions[id] = new List<IfcProduct>()).Add(product);
                if (LibraryClassification.FittingCode(_document.ElementTypes.FirstOrDefault(type => type.Id == fitting.Owner.TypeId)?.ClassificationCode) is { } code)
                    _fittingCodes.Add((code, fitting.Id));
            }

            // The rest joined where they meet: runs straight on from each other, and runs ending at a fitting's connector.
            static double Apart(BIMDesigner.Core.Geometry.Point3D a, BIMDesigner.Core.Geometry.Point3D b) =>
                Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));
            var runEnds = placedPorts.Where(entry => segments.ContainsKey(entry.Owner)).ToList();
            foreach (var (at, port, owner) in runEnds)
                foreach (var (otherAt, other, otherOwner) in placedPorts)
                {
                    if (joined.Contains(port)) break;
                    if (otherOwner == owner || ReferenceEquals(port, other) || joined.Contains(other)) continue;
                    var touch = ducts.Contains(owner) ? DuctNetworks.Touch : PipeNetworks.Touch;
                    if (Apart(at, otherAt) > touch) continue;
                    if (other.SystemType != port.SystemType) continue;
                    joined.Add(port);
                    joined.Add(other);
                    var (relating, related) = other.FlowDirection == IfcFlowDirectionEnum.SOURCE ? (other, port) : (port, other);
                    New<IfcRelConnectsPorts>(relation =>
                    {
                        relation.RelatingPort = relating;
                        relation.RelatedPort = related;
                    });
                }

            // Each busway with its units and the boards it feeds, as a system of its own (round 245).
            foreach (var network in Busways.Of(_document))
            {
                var on = network.Runs.SelectMany(run => (carriers.TryGetValue(run.Id, out var bar) ? new[] { bar } : Array.Empty<IfcProduct>()).Concat(jointed.GetValueOrDefault(run.Id) ?? new List<IfcProduct>()))
                    .Concat(network.Taps.Select(tap => _products.GetValueOrDefault(tap.Board.Id)).OfType<IfcProduct>()).Distinct().ToList();
                if (on.Count == 0) continue;
                var supply = New<IfcDistributionSystem>(each =>
                {
                    each.GlobalId = PartId(network.Runs[0].Id, 0xE4, 0xEC).ToIfc();
                    each.Name = network.Source is { } source ? $"Busway from {Busways.NameOf(_document, source)}" : "Busway";
                    each.LongName = "Power";
                    each.PredefinedType = IfcDistributionSystemEnum.ELECTRICAL;
                });
                New<IfcRelAssignsToGroup>(relation =>
                {
                    relation.RelatingGroup = supply;
                    relation.RelatedObjects.AddRange(on);
                });
                New<IfcRelServicesBuildings>(relation =>
                {
                    relation.RelatingSystem = supply;
                    relation.RelatedBuildings.Add(building);
                });
            }

            var systems = _document.All<MepSystem>().ToList();
            if (systems.Count == 0) return;

            var groups = new List<IfcSystem>();
            foreach (var system in systems)
            {
                var members = MepSystems.MembersOf(_document, system)
                    .Select(member => _products.TryGetValue(member.Id, out var product) ? product : null).OfType<IfcProduct>()
                    .Concat(PipeNetworks.PipesOf(_document, system).Select(pipe => segments.GetValueOrDefault(pipe.Id)).OfType<IfcProduct>())
                    .Concat(DuctNetworks.DuctsOf(_document, system).Select(duct => segments.GetValueOrDefault(duct.Id)).OfType<IfcProduct>())
                    .Concat(_document.Elements.OfType<CableCarrier>().Where(carrier => carrier.Circuits.Contains(system.Id)).Select(carrier => carriers.GetValueOrDefault(carrier.Id)).OfType<IfcProduct>())
                    .Concat(junctions.GetValueOrDefault(system.Id) ?? new List<IfcProduct>())
                    .Concat(valves.GetValueOrDefault(system.Id) ?? new List<IfcProduct>())
                    .ToList();
                IfcDistributionSystem group = system.Kind == SystemKind.Power ? New<IfcDistributionCircuit>() : New<IfcDistributionSystem>();
                group.GlobalId = system.Id.ToIfc();
                group.Name = system.Name;
                group.LongName = system.Kind == SystemKind.Power ? $"{system.Use.Title()} circuit" : system.Kind.Title();
                group.PredefinedType = PredefinedType(system);
                groups.Add(group);

                // A circuit: its breaker, a protective device at its board, and what it comes to.
                if (system.Kind == SystemKind.Power && Circuits.Design(_document, system) is { } design)
                {
                    WriteSet(group, "Pset_DistributionSystemTypeElectrical", new Dictionary<string, IfcValue?>
                    {
                        ["NumberOfLiveConductors"] = new IfcCountMeasure(design.Voltage > Circuits.Uk ? 3 : 2),
                        ["MaximumAllowedVoltageDrop"] = new IfcElectricVoltageMeasure(design.DropLimit),
                        ["NetImpedance"] = design.Impedance > 0 ? new IfcElectricResistanceMeasure(design.Impedance) : null
                    });
                    if (MepSystems.SourceOf(_document, system) is { } board && _products.TryGetValue(board.Id, out var boardProduct))
                    {
                        var us = _document.ProjectInformation.ClearanceStandard.IsUs();
                        var device = New<Xbim.Ifc4.ElectricalDomain.IfcProtectiveDevice>(each =>
                        {
                            each.GlobalId = PartId(system.Id, 0xB2, 0xEA).ToIfc();
                            each.Name = $"{system.Name} breaker";
                            each.ObjectType = us ? $"{design.Breaker:0} A" : $"{design.Curve}{design.Breaker:0} {(system.Rcd ? "RCBO" : "MCB")}";
                            each.PredefinedType = system.Rcd ? IfcProtectiveDeviceTypeEnum.RESIDUALCURRENTCIRCUITBREAKER : IfcProtectiveDeviceTypeEnum.CIRCUITBREAKER;
                            each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                            {
                                placement.PlacementRelTo = boardProduct.ObjectPlacement;
                                placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
                            });
                        });
                        Contain(board, device);
                        WriteSet(device, "Pset_ElectricalDeviceCommon", new Dictionary<string, IfcValue?>
                        {
                            ["RatedCurrent"] = new IfcElectricCurrentMeasure(design.Breaker),
                            ["RatedVoltage"] = new IfcElectricVoltageMeasure(design.Voltage)
                        });
                        members.Add(device);
                    }
                }

                if (members.Count > 0)
                    New<IfcRelAssignsToGroup>(relation =>
                    {
                        relation.RelatingGroup = group;
                        relation.RelatedObjects.AddRange(members);
                    });

                // The equipment feeding it hosts it at the port it leaves by.
                if (system.SourceId is { } source && ports.TryGetValue((source, system.Kind, true), out var feeding))
                    New<IfcRelAssignsToProduct>(relation =>
                    {
                        relation.RelatingProduct = feeding;
                        relation.RelatedObjects.Add(group);
                    });
            }

            // Each consumer unit's circuits make up its power system.
            foreach (var board in systems.Where(system => system.Kind == SystemKind.Power && MepSystems.SourceOf(_document, system) is not null).GroupBy(system => system.SourceId!.Value))
            {
                var circuits = board.Select(circuit => groups[systems.IndexOf(circuit)]).ToList();
                var name = _document.Find<Component>(board.Key) is { } unit ? _document.FindType<ComponentType>(unit.TypeId)?.Name ?? "Consumer unit" : "Consumer unit";
                var supply = New<IfcDistributionSystem>(power =>
                {
                    power.GlobalId = PartId(board.Key, 0xE1, 0xEC).ToIfc();
                    power.Name = $"{name} supply";
                    power.LongName = "Power";
                    power.PredefinedType = IfcDistributionSystemEnum.ELECTRICAL;
                });
                groups.Add(supply);
                New<IfcRelAggregates>(relation =>
                {
                    relation.RelatingObject = supply;
                    relation.RelatedObjects.AddRange(circuits);
                });
            }

            foreach (var group in groups)
                New<IfcRelServicesBuildings>(relation =>
                {
                    relation.RelatingSystem = group;
                    relation.RelatedBuildings.Add(building);
                });
        }

        /// <summary>A pipe as an IfcPipeSegment on its storey: its round body - stopping at its fittings - its size and material, and its length.</summary>
        private IfcProduct? ExportPipe(Pipe pipe, (double Start, double End) trim)
        {
            if (PipeModel.Mesh(_document, pipe, trim) is not { } mesh) return null;
            var storey = StoreyOf(pipe);
            var elevation = _document.FindLevel(pipe.LevelId)?.Elevation ?? 0;
            var type = _document.FindType<PipeType>(pipe.TypeId);
            var segment = New<Xbim.Ifc4.HvacDomain.IfcPipeSegment>(each =>
            {
                each.GlobalId = pipe.Id.ToIfc();
                each.Name = $"{(type is null ? "Pipe" : type.Name)} {pipe.SizeName(type)}";
                each.ObjectType = pipe.Vent ? "Ventilating pipe" : pipe.Kind.Title();
                each.Tag = pipe.Mark;
                each.PredefinedType = type?.Material.Like() == PipeMaterial.PeX ? IfcPipeSegmentTypeEnum.FLEXIBLESEGMENT : IfcPipeSegmentTypeEnum.RIGIDSEGMENT;
                each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
                });
                each.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - elevation));
            });
            Contain(pipe, segment);
            if (type is not null) MadeOfNamed(segment, PipeType.Title(type.Material));
            WriteSet(segment, "Pset_PipeSegmentTypeCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = type is null || string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["NominalDiameter"] = new IfcPositiveLengthMeasure(pipe.Diameter),
                ["InnerDiameter"] = type is null ? null : new IfcPositiveLengthMeasure(PipeSizes.Nearest(type.Material, pipe.Diameter).Inside),
                ["OuterDiameter"] = new IfcPositiveLengthMeasure(pipe.Diameter)
            });
            return segment;
        }

        /// <summary>
        /// A cable tray, ladder, basket, trunking or conduit as an IfcCableCarrierSegment of its kind, or a busway as an IfcCableSegment, a busbar segment, on its storey
        /// (rounds 186, 245): its body, stopping at its fittings; its type mark in the common set of its class and its size in its kind's; its base quantities with the rest.
        /// </summary>
        private IfcProduct? ExportElectrical(ElectricalRun run, (double Start, double End) trim)
        {
            var mesh = run switch
            {
                CableTray tray => CableTrayModel.Mesh(_document, tray, trim),
                Conduit conduit => ConduitModel.Mesh(_document, conduit, trim),
                Busway busway => BuswayModel.Mesh(_document, busway, trim),
                _ => null
            };
            if (mesh is null) return null;
            var storey = StoreyOf(run);
            var elevation = _document.FindLevel(run.LevelId)?.Elevation ?? 0;
            var type = _document.ElementTypes.FirstOrDefault(each => each.Id == run.TypeId);
            var kind = (type as CableTrayType)?.Kind ?? CarrierKind.Perforated;
            IfcFlowSegment segment = run is Busway
                ? New<Xbim.Ifc4.ElectricalDomain.IfcCableSegment>(each => each.PredefinedType = IfcCableSegmentTypeEnum.BUSBARSEGMENT)
                : New<Xbim.Ifc4.ElectricalDomain.IfcCableCarrierSegment>(each => each.PredefinedType = run is Conduit ? IfcCableCarrierSegmentTypeEnum.CONDUITSEGMENT : kind switch
                {
                    CarrierKind.Ladder => IfcCableCarrierSegmentTypeEnum.CABLELADDERSEGMENT,
                    CarrierKind.Trunking => IfcCableCarrierSegmentTypeEnum.CABLETRUNKINGSEGMENT,
                    _ => IfcCableCarrierSegmentTypeEnum.CABLETRAYSEGMENT
                });
            segment.GlobalId = run.Id.ToIfc();
            segment.Name = $"{type?.Name ?? (run is Conduit ? "Conduit" : run is Busway ? "Busway" : "Cable tray")} {run.SizeSaid(_document)}";
            segment.ObjectType = run switch { Conduit => ConduitType.Title((type as ConduitType)?.Material ?? ConduitMaterial.GalvanisedSteel), Busway => "Busbar trunking", _ => CableTrayType.Title(kind) };
            segment.Tag = run.Mark;
            segment.ObjectPlacement = New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
            });
            segment.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - elevation));
            Contain(run, segment);
            if (IfcMaterials.Of(_document, run) is { } made) MadeOfNamed(segment, made.Name);
            WriteSet(segment, run is Busway ? "Pset_CableSegmentTypeCommon" : "Pset_CableCarrierSegmentTypeCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = type is null || string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark)
            });
            var (width, height, _) = run.Section(_document);
            if (run is Busway bars)
            {
                WriteSet(segment, "Pset_CableSegmentTypeBusBarSegment", new Dictionary<string, IfcValue?> { ["IsHorizontalBusbar"] = new IfcBoolean(!run.Upright) });
                WriteSet(segment, "Pset_ElectricalDeviceCommon", new Dictionary<string, IfcValue?>
                {
                    ["RatedCurrent"] = new IfcElectricCurrentMeasure(bars.Size(_document).Rating),
                    ["RatedVoltage"] = type is BuswayType { Voltage: var volts } ? new IfcElectricVoltageMeasure(volts) : null
                });
            }
            else
                WriteSet(segment, run is Conduit ? "Pset_CableCarrierSegmentTypeConduitSegment" : kind switch
                {
                    CarrierKind.Ladder => "Pset_CableCarrierSegmentTypeCableLadderSegment",
                    CarrierKind.Trunking => "Pset_CableCarrierSegmentTypeCableTrunkingSegment",
                    _ => "Pset_CableCarrierSegmentTypeCableTraySegment"
                }, new Dictionary<string, IfcValue?>
                {
                    ["NominalWidth"] = new IfcPositiveLengthMeasure(width),
                    ["NominalHeight"] = new IfcPositiveLengthMeasure(height),
                    ["IsRigid"] = run is Conduit ? new IfcBoolean(true) : null
                });
            return segment;
        }

        /// <summary>
        /// A cable tray's, a conduit's or a busway's fitting (round 245), placed at its centre on its owner's storey: a tray's or a conduit's bend, tee, cross or reducer as
        /// an IfcCableCarrierFitting; a box as an IfcJunctionBox with its size; a busway's elbow, tee, reducer, tap-off or feed unit as an IfcCableFitting.
        /// </summary>
        private IfcProduct? ExportCarrierFitting(CarrierFitting fitting)
        {
            if (CarrierFittings.Mesh(_document, fitting) is not { } mesh) return null;
            var storey = StoreyOf(fitting.Owner);
            var elevation = _document.FindLevel(fitting.Owner.LevelId)?.Elevation ?? 0;
            var at = fitting.At;
            IfcFlowFitting product = fitting.Kind == CarrierFittingKind.Box
                ? New<Xbim.Ifc4.ElectricalDomain.IfcJunctionBox>(each => each.PredefinedType = IfcJunctionBoxTypeEnum.POWER)
                : fitting.Owner is Busway
                    ? New<Xbim.Ifc4.ElectricalDomain.IfcCableFitting>(each => each.PredefinedType = fitting.Kind switch
                    {
                        CarrierFittingKind.Bend => IfcCableFittingTypeEnum.CONNECTOR,
                        CarrierFittingKind.Reducer or CarrierFittingKind.EndFeed => IfcCableFittingTypeEnum.TRANSITION,
                        _ => IfcCableFittingTypeEnum.JUNCTION
                    })
                    : New<Xbim.Ifc4.ElectricalDomain.IfcCableCarrierFitting>(each =>
                    {
                        each.PredefinedType = fitting.Kind switch
                        {
                            CarrierFittingKind.Bend => IfcCableCarrierFittingTypeEnum.BEND,
                            CarrierFittingKind.Tee => IfcCableCarrierFittingTypeEnum.TEE,
                            CarrierFittingKind.Cross => IfcCableCarrierFittingTypeEnum.CROSS,
                            CarrierFittingKind.Reducer => IfcCableCarrierFittingTypeEnum.REDUCER,
                            _ => IfcCableCarrierFittingTypeEnum.USERDEFINED
                        };
                    });
            product.GlobalId = fitting.Id.ToIfc();
            product.Name = $"{fitting.Name} {fitting.SizeName}";
            product.ObjectType = fitting.Name;
            product.ObjectPlacement = New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(at.X, at.Y, at.Z - elevation));
            });
            product.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X - at.X, point.Y - at.Y, point.Z - at.Z));
            Contain(fitting.Owner, product);
            if (IfcMaterials.Of(_document, fitting.Owner) is { } made) MadeOfNamed(product, made.Name);
            if (fitting.Kind == CarrierFittingKind.Box && mesh.Bounds() is { } box)
                WriteSet(product, "Pset_JunctionBoxTypeCommon", new Dictionary<string, IfcValue?>
                {
                    ["NominalLength"] = new IfcPositiveLengthMeasure(fitting.Length),
                    ["NominalWidth"] = new IfcPositiveLengthMeasure(fitting.Length),
                    ["NominalHeight"] = new IfcPositiveLengthMeasure(box.Max.Z - box.Min.Z)
                });
            return product;
        }

        /// <summary>A duct as an IfcDuctSegment on its storey: its body - stopping at its fittings - its size and its length.</summary>
        private IfcProduct? ExportDuct(Duct duct, (double Start, double End) trim)
        {
            if (DuctModel.Mesh(_document, duct, trim) is not { } mesh) return null;
            var storey = StoreyOf(duct);
            var elevation = _document.FindLevel(duct.LevelId)?.Elevation ?? 0;
            var type = _document.FindType<DuctType>(duct.TypeId);
            var size = duct.Size(_document);
            var segment = New<Xbim.Ifc4.HvacDomain.IfcDuctSegment>(each =>
            {
                each.GlobalId = duct.Id.ToIfc();
                each.Name = $"{(type is null ? "Duct" : type.Name)} {size.Name}";
                each.ObjectType = duct.Kind.Title();
                each.Tag = duct.Mark;
                each.PredefinedType = type?.Material == DuctMaterial.Flexible ? IfcDuctSegmentTypeEnum.FLEXIBLESEGMENT : IfcDuctSegmentTypeEnum.RIGIDSEGMENT;
                each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
                });
                each.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - elevation));
            });
            Contain(duct, segment);
            if (type is not null) MadeOfNamed(segment, DuctMaterialName(type.Material));
            WriteSet(segment, "Pset_DuctSegmentTypeCommon", new Dictionary<string, IfcValue?>
            {
                ["Reference"] = type is null || string.IsNullOrEmpty(type.TypeMark) ? null : new IfcIdentifier(type.TypeMark),
                ["Shape"] = new IfcLabel(size.Shape == DuctShape.Round ? "ROUND" : "RECTANGULAR"),
                ["NominalDiameterOrWidth"] = new IfcPositiveLengthMeasure(size.Width),
                ["NominalHeight"] = size.Shape == DuctShape.Round ? null : new IfcPositiveLengthMeasure(size.Height)
            });
            return segment;
        }

        /// <summary>A fire damper where a duct passes through a fire-separating wall or floor: an IfcDamper there, as big as the duct and the wall or floor is thick.</summary>
        private void ExportDamper(Duct duct, BIMDesigner.Core.Geometry.Point2D at, double thickness, double? height, int index)
        {
            var piece = new Duct
            {
                Id = PartId(duct.Id, (byte)(0x40 + index), 0xDA), TypeId = duct.TypeId, LevelId = duct.LevelId,
                Width = duct.Width + 20, Height = duct.Height + 20, Kind = duct.Kind
            };
            if (height is { } z)
                (piece.Start, piece.End, piece.StartOffset, piece.EndOffset) = (at, at, z - thickness / 2, z + thickness / 2);
            else
            {
                var direction = (duct.End - duct.Start).NormalisedOrDefault(BIMDesigner.Core.Geometry.Vector2D.UnitX);
                var t = duct.Start.DistanceTo(at) / Math.Max(1, duct.Start.DistanceTo(duct.End));
                var offset = duct.StartOffset + (duct.EndOffset - duct.StartOffset) * t;
                (piece.Start, piece.End, piece.StartOffset, piece.EndOffset) = (at - direction * (thickness / 2), at + direction * (thickness / 2), offset, offset);
            }
            if (DuctModel.Mesh(_document, piece, (0, 0)) is not { } mesh) return;
            var storey = StoreyOf(duct);
            var elevation = _document.FindLevel(duct.LevelId)?.Elevation ?? 0;
            var damper = New<Xbim.Ifc4.HvacDomain.IfcDamper>(each =>
            {
                each.GlobalId = piece.Id.ToIfc();
                each.Name = Duct.Describe(duct.FireProtection);
                each.PredefinedType = duct.FireProtection == FireProtection.FireAndSmokeDamper ? IfcDamperTypeEnum.FIRESMOKEDAMPER : IfcDamperTypeEnum.FIREDAMPER;
                each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
                });
                each.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - elevation));
            });
            Contain(duct, damper);
        }

        /// <summary>The fittings' classification codes, by their ids, for <see cref="ExportClassifications"/> to write with the rest.</summary>
        private readonly List<(string Code, Guid Id)> _fittingCodes = new();

        /// <summary>
        /// A fitting where pipes or ducts meet (round 187) as an IfcPipeFitting or IfcDuctFitting - a bend, a junction or a transition - placed at its centre on its
        /// owner's storey: its body; a pipe bend's angle and radius (Pset_PipeFittingTypeBend), a pipe junction's kind, its branch's angle and a drain's sweep
        /// (Pset_PipeFittingTypeJunction); a duct fitting's inside roughness (Pset_DuctFittingOccurrence); its base quantities.
        /// </summary>
        private IfcProduct? ExportFitting(ServiceFitting fitting)
        {
            if (ServiceFittings.Mesh(fitting) is not { } mesh) return null;
            var storey = StoreyOf(fitting.Owner);
            var elevation = _document.FindLevel(fitting.Owner.LevelId)?.Elevation ?? 0;
            var at = fitting.At;
            IfcFlowFitting product = fitting.Ducted
                ? New<Xbim.Ifc4.HvacDomain.IfcDuctFitting>(each => each.PredefinedType = fitting.Kind switch
                {
                    FittingKind.Bend => IfcDuctFittingTypeEnum.BEND,
                    FittingKind.Reducer or FittingKind.Transition => IfcDuctFittingTypeEnum.TRANSITION,
                    _ => IfcDuctFittingTypeEnum.JUNCTION
                })
                : New<Xbim.Ifc4.HvacDomain.IfcPipeFitting>(each => each.PredefinedType = fitting.Kind switch
                {
                    FittingKind.Bend => IfcPipeFittingTypeEnum.BEND,
                    FittingKind.Reducer or FittingKind.Transition => IfcPipeFittingTypeEnum.TRANSITION,
                    _ => IfcPipeFittingTypeEnum.JUNCTION
                });
            product.GlobalId = fitting.Id.ToIfc();
            product.Name = $"{fitting.Name} {fitting.SizeName}";
            product.ObjectType = fitting.Carries.Title();
            product.ObjectPlacement = New<IfcLocalPlacement>(placement =>
            {
                placement.PlacementRelTo = storey?.ObjectPlacement;
                placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(at.X, at.Y, at.Z - elevation));
            });
            product.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X - at.X, point.Y - at.Y, point.Z - at.Z));
            Contain(fitting.Owner, product);

            // Made as its runs are.
            if (_document.FindType<PipeType>(fitting.Owner.TypeId) is { } pipeType) MadeOfNamed(product, PipeType.Title(pipeType.Material));
            else if (_document.FindType<DuctType>(fitting.Owner.TypeId) is { } ductType) MadeOfNamed(product, DuctMaterialName(ductType.Material));

            if (!fitting.Ducted && fitting.Kind == FittingKind.Bend)
                WriteSet(product, "Pset_PipeFittingTypeBend", new Dictionary<string, IfcValue?>
                {
                    ["BendAngle"] = new IfcPositivePlaneAngleMeasure(fitting.Angle * Math.PI / 180),
                    ["BendRadius"] = fitting.Radius > 0 ? new IfcPositiveLengthMeasure(fitting.Radius) : null
                });
            else if (!fitting.Ducted && fitting.Kind is FittingKind.Tee or FittingKind.Cross or FittingKind.Junction)
                WriteSet(product, "Pset_PipeFittingTypeJunction", new Dictionary<string, IfcValue?>
                {
                    ["JunctionType"] = new IfcLabel(fitting.Kind switch { FittingKind.Tee => "TEE", FittingKind.Cross => "CROSS", _ => "OTHER" }),
                    ["JunctionLeftAngle"] = fitting.Angle > 0 ? new IfcPositivePlaneAngleMeasure(fitting.Angle * Math.PI / 180) : null,
                    ["JunctionLeftRadius"] = fitting.Sweep > 0 ? new IfcPositiveLengthMeasure(fitting.Sweep) : null
                });
            else if (fitting.Ducted && _document.FindType<DuctType>(fitting.Owner.TypeId) is { } ductType)
                WriteSet(product, "Pset_DuctFittingOccurrence", new Dictionary<string, IfcValue?>
                {
                    ["InteriorRoughnessCoefficient"] = new IfcPositiveLengthMeasure(DuctSizes.Roughness(ductType.Material))
                });

            WriteQuantities(product, BaseQuantities.Fitting(fitting));
            return product;
        }

        /// <summary>What a duct is made of, as a material is named: galvanised steel, rigid PVC, or flexible duct's aluminium laminate.</summary>
        private static string DuctMaterialName(DuctMaterial material) => material switch
        {
            DuctMaterial.Pvc => "PVC",
            DuctMaterial.Flexible => "Aluminium Laminate",
            _ => "Galvanised Steel"
        };

        /// <summary>A valve on a pipe as an IfcValve: its barrel on the pipe, what it does as IFC's predefined types name it.</summary>
        private IfcProduct? ExportValve(PipeValve valve, Pipe pipe)
        {
            if (PipeValves.Mesh(_document, valve) is not { } mesh) return null;
            var storey = StoreyOf(pipe);
            var elevation = _document.FindLevel(pipe.LevelId)?.Elevation ?? 0;
            var product = New<Xbim.Ifc4.HvacDomain.IfcValve>(each =>
            {
                each.GlobalId = valve.Id.ToIfc();
                each.Name = $"{valve.Kind.Title()} {pipe.SizeName(_document.FindType<PipeType>(pipe.TypeId))}";
                each.ObjectType = pipe.Kind.Title();
                each.Tag = valve.Mark;
                each.PredefinedType = valve.Kind switch
                {
                    ValveKind.Stop => IfcValveTypeEnum.STOPCOCK,
                    ValveKind.DoubleCheck => IfcValveTypeEnum.DOUBLECHECK,
                    ValveKind.DrainOff => IfcValveTypeEnum.DRAWOFFCOCK,
                    ValveKind.AntiFlooding => IfcValveTypeEnum.CHECK,
                    ValveKind.ThermostaticMixing => IfcValveTypeEnum.MIXING,
                    _ => IfcValveTypeEnum.ISOLATING
                };
                each.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = storey?.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis => axis.Location = Point3D(0, 0, 0));
                });
                each.Representation = TessellatedBody(new[] { mesh }, point => new BIMDesigner.Core.Geometry.Point3D(point.X, point.Y, point.Z - elevation));
            });
            Contain(valve, product);
            return product;
        }

        /// <summary>One connector of a fitting as a port, placed in the fitting's own frame.</summary>
        private IfcDistributionPort Port(Component component, IfcDistributionElement element, PlacedConnector placed, int index)
        {
            var connector = placed.Connector;
            var storeyElevation = _document.FindLevel(component.LevelId)?.Elevation ?? 0;
            var turn = component.Rotation * Math.PI / 180;
            var (cos, sin) = (Math.Cos(turn), Math.Sin(turn));
            (double X, double Y) Local(double x, double y) => (x * cos + y * sin, -x * sin + y * cos);

            var (x, y) = Local(placed.At.X - component.Location.X, placed.At.Y - component.Location.Y);
            // The axis along the flow: away from the fitting at a source, toward it at a sink.
            var sign = connector.Direction == ConnectorFlow.In ? -1 : 1;
            var (ax, ay) = Local(placed.Points.X * sign, placed.Points.Y * sign);
            var az = placed.Points.Z * sign;
            var (rx, ry, rz) = Math.Abs(az) > 0.9 ? (1.0, 0.0, 0.0) : (0.0, 0.0, 1.0);

            return New<IfcDistributionPort>(port =>
            {
                port.GlobalId = PartId(component.Id, (byte)(0x30 + index), 0xC0).ToIfc();
                port.Name = connector.Name;
                port.FlowDirection = connector.Direction switch
                {
                    ConnectorFlow.In => IfcFlowDirectionEnum.SINK,
                    ConnectorFlow.Out => IfcFlowDirectionEnum.SOURCE,
                    _ => IfcFlowDirectionEnum.SOURCEANDSINK
                };
                port.PredefinedType = connector.Domain switch
                {
                    ConnectorDomain.Pipe => IfcDistributionPortTypeEnum.PIPE,
                    ConnectorDomain.Duct => IfcDistributionPortTypeEnum.DUCT,
                    _ => IfcDistributionPortTypeEnum.CABLE
                };
                port.SystemType = SystemType(connector.Kind);
                port.ObjectPlacement = New<IfcLocalPlacement>(placement =>
                {
                    placement.PlacementRelTo = element.ObjectPlacement;
                    placement.RelativePlacement = New<IfcAxis2Placement3D>(axis =>
                    {
                        axis.Location = Point3D(x, y, placed.At.Z - storeyElevation);
                        axis.Axis = Direction(ax, ay, az);
                        axis.RefDirection = Direction(rx, ry, rz);
                    });
                });
            });
        }

        /// <summary>What a system is in IFC4: its kind - and a circuit for the lights a lighting one.</summary>
        private static IfcDistributionSystemEnum PredefinedType(MepSystem system) =>
            system.Kind == SystemKind.Power && system.Use == CircuitUse.Lighting ? IfcDistributionSystemEnum.LIGHTING : SystemType(system.Kind);

        private static IfcDistributionSystemEnum SystemType(SystemKind kind) => kind switch
        {
            SystemKind.ColdWater => IfcDistributionSystemEnum.DOMESTICCOLDWATER,
            SystemKind.HotWater => IfcDistributionSystemEnum.DOMESTICHOTWATER,
            SystemKind.Heating => IfcDistributionSystemEnum.HEATING,
            SystemKind.ChilledWater => IfcDistributionSystemEnum.CHILLEDWATER,
            SystemKind.Foul => IfcDistributionSystemEnum.DRAINAGE,
            SystemKind.Rainwater => IfcDistributionSystemEnum.RAINWATER,
            SystemKind.Gas => IfcDistributionSystemEnum.GAS,
            SystemKind.ExtractAir => IfcDistributionSystemEnum.EXHAUST,
            SystemKind.SupplyAir or SystemKind.OutsideAir => IfcDistributionSystemEnum.VENTILATION,
            // IFC4 has no return air of its own: an air conditioning system, its name saying it returns.
            SystemKind.ReturnAir => IfcDistributionSystemEnum.AIRCONDITIONING,
            SystemKind.Power => IfcDistributionSystemEnum.ELECTRICAL,
            SystemKind.Switching => IfcDistributionSystemEnum.CONTROL,
            SystemKind.Sprinkler => IfcDistributionSystemEnum.FIREPROTECTION,
            _ => IfcDistributionSystemEnum.SIGNAL
        };
    }
}
