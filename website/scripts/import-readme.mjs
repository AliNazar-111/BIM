// Builds the documentation pages from the repository's README.md.
//
// The README's "Using the app" table holds one row per task the app can do, in the order
// they were added. This sorts them into topics - a run of rows belongs to the topic of the
// marker row that starts it - and writes each topic as a page, one heading per task, with
// an overview page for each area, the documentation home and an A to Z of every task.
// The README's developer sections become the "For developers" pages.
//
// Every page written here carries GENERATED in it. A page without it has been taken over
// by hand and is never written over, so a page can be rewritten properly one at a time
// while the rest keep following the README.
//
//   node scripts/import-readme.mjs          (npm run docs:import)

import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import GithubSlugger from 'github-slugger'; // what Starlight makes heading ids with

const site = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const readmePath = path.resolve(site, '..', 'README.md');
const docs = path.join(site, 'src', 'content', 'docs');

const GENERATED = 'generated from README.md by scripts/import-readme.mjs';
const MD_MARK = `<!-- ${GENERATED}. Delete this line to edit the page by hand. -->`;
const MDX_MARK = `{/* ${GENERATED}. Delete this line to edit the page by hand. */}`;

// ---------------------------------------------------------------------------------------
// The areas and their topics: [slug, title, what it covers].

const AREAS = [
	{
		dir: 'getting-started',
		title: 'Getting started',
		blurb: 'Install the app, make a first project, and learn the parts of the window.',
		first: 10, // after the tours of the app, written by hand
		topics: [
			['projects-and-files', 'Projects and files', 'Start, open, save and close projects, get work back after a crash, and work in feet and inches.'],
			['selecting-and-editing', 'Selecting and editing', 'Select, move, copy, mirror, array, align, rotate, group, pin, trim, delete and undo.'],
			['working-in-the-app', 'Working in the app', 'Views side by side and on a second screen, panning and zooming, themes, your own shortcuts, long jobs and when something goes wrong.'],
		],
	},
	{
		dir: 'architecture',
		title: 'Architecture',
		blurb: 'Walls, floors, roofs, stairs, doors, windows, curtain walls, columns, rooms and furniture.',
		topics: [
			['levels-and-grids', 'Levels and grids', 'The storeys, levels and gridlines everything stands on.'],
			['walls', 'Walls', 'Draw, shape, join, type and finish walls, from a straight partition to a log wall.'],
			['curtain-walls', 'Curtain walls', 'Glazed walls: their grids, panels, mullions, doors and shopfronts.'],
			['doors-and-windows', 'Doors and windows', 'Place, flip and size doors and windows, divide them with bars and mullions, and check them.'],
			['floors-and-ceilings', 'Floors and ceilings', 'Sketch floors and ceilings, with holes, slab edges and a span direction.'],
			['roofs', 'Roofs', 'Pitched, flat, extruded and round roofs, dormers, eaves, gutters, chimneys and roof windows.'],
			['stairs-ramps-railings', 'Stairs, ramps and railings', 'Stairs, ramps, railings and guarding, and their checks.'],
			['columns', 'Architectural columns', 'Columns of any section, tapered, fluted or classical, standing free or built into walls.'],
			['rooms', 'Rooms', 'Rooms, where they are parted without a wall, and whether they are big enough.'],
			['components', 'Components and furniture', 'Furniture and fittings on floors, walls and slabs, the clear space they need, and counted room by room.'],
			['kitchens-and-bathrooms', 'Kitchens and bathrooms', 'Fit out kitchens, showers and bathrooms, with their planning checks.'],
			['families', 'Families', 'Components of your own: sketched solids and voids, parameters and formulas, or a 3D model loaded in.'],
			['house-styles', 'House styles', 'Bay windows, thatch, shutters, half-timbering, split levels, and US house types and finishes.'],
		],
	},
	{
		dir: 'structure',
		title: 'Structure',
		blurb: 'Frames, floors and foundations, their reinforcement, and the analysis and design of the structure.',
		topics: [
			['framing', 'Framing', 'Beams, structural columns, braces, trusses, joists and steel joints.'],
			['structural-floors', 'Structural floors', 'Composite floors on steel decks, hollowcore planks and cross laminated timber.'],
			['foundations', 'Foundations', 'Footings, pads, rafts, piles and ground beams, stepped up a slope and checked.'],
			['reinforcement', 'Reinforcement', "Bars in foundations and a concrete frame, bent to BS 8666's shapes and scheduled."],
			['analysis', 'Structural analysis', 'The analytical model, supports, loads, analysis here or in another program, and checks for fire, vibration, robustness and earthquakes.'],
		],
	},
	{
		dir: 'services',
		title: 'Building services',
		blurb: 'Water, drainage, heating, ventilation and electrics: drawn, sized and checked.',
		topics: [
			['systems', 'Systems and fittings', 'Place fittings, make and change systems, and draw the services plans.'],
			['water', 'Water', 'Draw and size pipes, put in valves, and work out how much water a house uses.'],
			['drainage', 'Drainage', 'Drains and stacks, ventilating pipes, pumped drainage and long sections.'],
			['heating-and-energy', 'Heating and energy', 'Heat loss and US loads, radiators, SAP 10.3, overheating, heating and gas pipes, and sprinklers.'],
			['ventilation', 'Ventilation', 'Heat recovery, natural and extract ventilation, and ducts through fire-separating walls and floors.'],
			['electrical', 'Electrical', 'Circuits, the board, lighting and switching, smoke alarms and cable trays.'],
			['services-coordination', 'Services coordination', "Clash tests, holes in joists, builder's work, supports, gbXML, and the services in COBie and costs."],
		],
	},
	{
		dir: 'site',
		title: 'Site',
		blurb: 'The ground the building stands on, and the building blocked out as a mass.',
		topics: [
			['ground', 'The ground', 'Model and grade the ground, read heights, and put in trees, cars and people.'],
			['massing-and-planning', 'Massing and planning', 'Block out a building as a mass, the property line, planning drawings and where the site is on the earth.'],
		],
	},
	{
		dir: 'regulations',
		title: 'Regulations and checks',
		blurb: "How the model is checked against England's Approved Documents and the US codes while you work.",
		topics: [
			['checking', 'Checking the model', 'Everything wrong with the model in one place, and walls, floors, roofs and fire ratings checked against the rules.'],
			['homes', 'Homes', 'Escape, fire, security, sound, access to M4(1), M4(2) and M4(3), and conversions.'],
			['other-buildings', 'Buildings other than homes', 'Offices, shops, restaurants, hotels and gyms: escape, fire separation, toilets, lifts and access.'],
			['healthcare', 'Healthcare', 'Care homes, hospitals and nurseries: circulation, ventilation, water, finishes, medical gases and call systems.'],
		],
	},
	{
		dir: 'views',
		title: 'Drawings and views',
		blurb: 'Plans, sections, elevations, 3D views, sheets, annotation and schedules.',
		topics: [
			['plans', 'Plans', 'Scale and detail, reflected ceiling plans, where a plan is cut, crop regions and scope boxes.'],
			['3d-views', '3D views', 'Orbit, pan and zoom, cameras, section boxes, and turning to a face or a corner.'],
			['sections-and-elevations', 'Sections and elevations', 'Sections, elevations, interior elevations and callouts.'],
			['view-control', 'View control', 'Detail level, view templates, filters, phases and design options.'],
			['sheets', 'Sheets and printing', 'Sheets and the views on them, PDF and drawing sets, signing and printing.'],
			['annotation', 'Annotation', 'Dimensions, tags, notes, detail lines, filled regions, keynotes and revisions.'],
			['rooms-and-areas', 'Room colours and areas', 'Colour schemes, area plans, BOMA and IPMS areas, and the space standard.'],
			['schedules', 'Schedules', 'Schedules of your own, sorted, calculated and formatted, and key schedules.'],
		],
	},
	{
		dir: 'visualise',
		title: 'Visualisation',
		blurb: 'Materials, rendering and walkthroughs, and what a person in the building sees.',
		topics: [
			['materials-and-rendering', 'Materials and rendering', 'Materials, painted faces, rendering, walkthroughs, and the model in Blender, Twinmotion, Lumion or Unreal.'],
			['people-and-daylight', 'People and daylight', 'Walk as someone, what a person sees, the view out, daylight and sunlight.'],
		],
	},
	{
		dir: 'coordination',
		title: 'Coordination and handover',
		blurb: 'IFC, DWG, links, clashes, issues, programme, cost and the data handed over at the end.',
		topics: [
			['ifc', 'IFC', 'Export and open IFC4 and IFC2x3, with base quantities, classification, materials and the site described.'],
			['dwg-and-pictures', 'DWG, DXF and pictures', 'Export and import DWG and DXF, and work over maps and aerial photographs.'],
			['links', 'Linked models', 'Link models and drawings, copy and monitor them, and clash test against them.'],
			['clashes-and-issues', 'Clashes, issues and model health', 'Find and group clashes, raise issues as BCF, compare two issues of a model, purge, and model readiness.'],
			['programme-and-cost', 'Programme and cost', 'A construction programme played in 3D, progress, cost plans and bills of quantities.'],
			['handover', 'Handover', 'Parameters, classification, COBie, the asset register, the maintenance plan and the O&M manual.'],
		],
	},
	{
		dir: 'collaboration',
		title: 'Working together',
		blurb: 'Several people working on one project at once.',
		topics: [
			['worksharing', 'Worksharing', 'Share a project, borrow what you change, synchronise, worksets and editing requests.'],
		],
	},
];

// The row that starts each run of rows, and the topic the run belongs to. A run ends where
// the next marker starts. Any change to the README's order that this misses fails loudly.
const RUNS = [
	['Start BIMDesigner', 'getting-started/projects-and-files'],
	['Draw a wall', 'architecture/walls'],
	['Stop drawing', 'getting-started/selecting-and-editing'],
	['When something goes wrong', 'getting-started/working-in-the-app'],
	['Get your work back after a crash', 'getting-started/projects-and-files'],
	['A ribbon tab wider than the window', 'getting-started/working-in-the-app'],
	['Storeys stand on their floor', 'architecture/levels-and-grids'],
	['Select', 'getting-started/selecting-and-editing'],
	['3D view', 'views/3d-views'],
	['See the model in its materials', 'visualise/materials-and-rendering'],
	['Make an interior elevation', 'views/sections-and-elevations'],
	['Detail level by view', 'views/view-control'],
	['Project and shared parameters', 'coordination/handover'],
	['Key schedules', 'views/schedules'],
	['Classification', 'coordination/handover'],
	['Find clashes', 'coordination/clashes-and-issues'],
	['See everything wrong with the model', 'regulations/checking'],
	['Purge Unused', 'coordination/clashes-and-issues'],
	['Make a construction programme', 'coordination/programme-and-cost'],
	['Walk as someone', 'visualise/people-and-daylight'],
	['Elevations', 'views/sections-and-elevations'],
	["Paint a wall's face", 'visualise/materials-and-rendering'],
	['Plan and 3D side by side', 'getting-started/working-in-the-app'],
	['Orbit / pan / zoom in 3D', 'views/3d-views'],
	['Manage levels', 'architecture/levels-and-grids'],
	['Reshape a wall', 'architecture/walls'],
	['Check a floor or roof against the rules', 'regulations/checking'],
	['Change the type of several walls', 'architecture/walls'],
	['Draw a curtain wall', 'architecture/curtain-walls'],
	['Add a skirting, cornice or groove', 'architecture/walls'],
	['Find what can be done to a selection', 'getting-started/selecting-and-editing'],
	["Set a plan's scale or detail", 'views/plans'],
	['Turn the 3D view to a face, edge or corner', 'views/3d-views'],
	['Place a door', 'architecture/doors-and-windows'],
	['Means of escape', 'regulations/homes'],
	['Toilets in offices and other buildings', 'regulations/other-buildings'],
	['Base quantities in the IFC', 'coordination/ifc'],
	['Bars in a concrete frame', 'structure/reinforcement'],
	['Steel joints as objects', 'structure/framing'],
	['Fire ratings said', 'regulations/checking'],
	['What fittings are made of', 'coordination/ifc'],
	['Model Readiness', 'coordination/clashes-and-issues'],
	['Cable trays', 'services/electrical'],
	['Pipe and duct fittings', 'services/systems'],
	['Bill of quantities', 'coordination/programme-and-cost'],
	['Storeys, the building and the site described', 'coordination/ifc'],
	['Where it is on the earth', 'site/massing-and-planning'],
	['Offices and banks', 'regulations/other-buildings'],
	['Care homes', 'regulations/healthcare'],
	['How a storey is planned for escape', 'regulations/other-buildings'],
	['Bay windows', 'architecture/house-styles'],
	['Conversions (material change of use)', 'regulations/homes'],
	['How many panes the bars make', 'architecture/doors-and-windows'],
	['Put a window in a curtain wall from the grid editor', 'architecture/curtain-walls'],
	['Place a window', 'architecture/doors-and-windows'],
	['Place a room', 'architecture/rooms'],
	['Stand an architectural column', 'architecture/columns'],
	['Place a component', 'architecture/components'],
	['Fit out a kitchen', 'architecture/kitchens-and-bathrooms'],
	['Count furniture and fittings room by room', 'architecture/components'],
	['Put in a shower', 'architecture/kitchens-and-bathrooms'],
	['Put in the services', 'services/systems'],
	['Draw pipes', 'services/water'],
	['Branch ventilating pipes', 'services/drainage'],
	['Size the pipes in the US', 'services/water'],
	['Lay the drainage', 'services/drainage'],
	['Work out the heat loss', 'services/heating-and-energy'],
	['Ventilate a home with heat recovery', 'services/ventilation'],
	["Design a home's circuits", 'services/electrical'],
	['Clash test the services', 'services/services-coordination'],
	['Put in cars, people and trees', 'site/ground'],
	['Check the clear space fittings need', 'architecture/components'],
	['Is the bedroom big enough', 'architecture/rooms'],
	['Put in a stair', 'architecture/stairs-ramps-railings'],
	['Put in a beam', 'structure/framing'],
	['Lay a composite floor on a steel deck', 'structure/structural-floors'],
	['Model the ground', 'site/ground'],
	['Put in a structural column', 'structure/framing'],
	['Put in footings', 'structure/foundations'],
	['Reinforce foundations and schedule the bars', 'structure/reinforcement'],
	['Frame with beams and joists', 'structure/framing'],
	['A visitable home, M4(1)', 'regulations/homes'],
	['Walls that carry', 'structure/analysis'],
	['Lay the ground out', 'site/ground'],
	['Block out a building as a mass', 'site/massing-and-planning'],
	['Read heights', 'site/ground'],
	['Draw a stair down, or in 3D', 'architecture/stairs-ramps-railings'],
	['Draw a component of your own', 'architecture/families'],
	['Turn a component already placed', 'architecture/components'],
	['Change a component family', 'architecture/families'],
	['Draw a gridline', 'architecture/levels-and-grids'],
	['Cut a section', 'views/sections-and-elevations'],
	['Open the sheet view', 'views/sheets'],
	['Export the model as IFC', 'coordination/ifc'],
	['Export a plan as DWG or DXF', 'coordination/dwg-and-pictures'],
	['Link a model', 'coordination/links'],
	['Share a project', 'collaboration/worksharing'],
	['Open a project with something wrong in it', 'getting-started/projects-and-files'],
	['Borrowing', 'collaboration/worksharing'],
	['Open .bimx files by double-clicking', 'getting-started/projects-and-files'],
	['Export a sheet as PDF', 'views/sheets'],
	['Dimension', 'views/annotation'],
	['Colour the rooms', 'views/rooms-and-areas'],
	['Reflected ceiling plans', 'views/plans'],
	['Rentable area (BOMA 2017)', 'views/rooms-and-areas'],
	['Lock a dimension', 'views/annotation'],
	['Schedules of your own', 'views/schedules'],
	['Lay a floor', 'architecture/floors-and-ceilings'],
	['Add a roof', 'architecture/roofs'],
	['Hide the floors behind a curtain wall', 'architecture/floors-and-ceilings'],
	['Choose a fascia', 'architecture/roofs'],
	['Split a wall', 'architecture/walls'],
	['Trim / extend', 'getting-started/selecting-and-editing'],
	['Pan', 'getting-started/working-in-the-app'],
	['Detail level', 'views/view-control'],
	['New / Open / Save', 'getting-started/projects-and-files'],
	['Undo / Redo', 'getting-started/selecting-and-editing'],
];

// Single rows that belong somewhere other than the run they sit in.
const ONE_OFFS = {
	'What a right-click offers': 'getting-started/selecting-and-editing',
	'Big buildings stay quick': 'getting-started/working-in-the-app',
	'Type a length while drawing': 'getting-started/working-in-the-app',
};

// ---------------------------------------------------------------------------------------
// Reading the README

const readme = fs.readFileSync(readmePath, 'utf8').replace(/\r\n/g, '\n');
const lines = readme.split('\n');

function sectionLines(heading) {
	const start = lines.indexOf(heading);
	if (start < 0) throw new Error(`README has no "${heading}"`);
	let end = start + 1;
	while (end < lines.length && !/^## /.test(lines[end])) end++;
	return lines.slice(start + 1, end);
}

/** The "Using the app" table's rows as { title, text }, and what follows the table. */
function readTasks() {
	const body = sectionLines('## Using the app');
	const header = body.findIndex((l) => l.startsWith('| Action | Input |'));
	const rows = [];
	let i = header + 2;
	for (; i < body.length && body[i].startsWith('| '); i++) {
		const row = body[i].replace(/^\| /, '').replace(/\s*\|\s*$/, '');
		const cut = row.indexOf(' | ');
		if (cut < 0) throw new Error(`A row with one cell: ${row.slice(0, 80)}`);
		rows.push({
			title: unescapePipes(row.slice(0, cut).trim()),
			text: withoutRounds(unescapePipes(row.slice(cut + 3).trim())),
		});
	}
	return { rows, after: body.slice(i) };
}

const unescapePipes = (s) => s.replace(/\\\|/g, '|');

/** The README notes which round of work added a thing; a reader of the website has no use for it. */
const withoutRounds = (s) =>
	s
		.replace(/ \(rounds? \d+(?:(?:, | and )\d+)*\)/g, '')
		.replace(/[,;] rounds? \d+(?:(?:, | and )\d+)*\)/g, ')')
		.replace(/A project from before round \d+/g, 'A project saved by an earlier version');

// ---------------------------------------------------------------------------------------
// Turning a row's one long cell into paragraphs

const ABBREVIATIONS = /(?:^|[\s(])(?:e\.g|i\.e|etc|No|no|Nos|Fig|cl|Cl|St|vs|approx|incl|Vol|vol|para|ch|Ch|Pt|pt|Rev|Inc|min|max|Ref|ref|[A-Z])$/;

/** Hides code spans from the text rules, and puts them back afterwards. */
function protectCode(text) {
	const codes = [];
	const hidden = text.replace(/`[^`]*`/g, (m) => `\u0000${codes.push(m) - 1}\u0000`);
	return { hidden, restore: (s) => s.replace(/\u0000(\d+)\u0000/g, (_, n) => codes[+n]) };
}

/** What Markdown would read as markup, made plain - outside code. */
function plain(hidden) {
	return hidden
		.replace(/&(?!lt;|gt;|amp;|#\d+;)/g, '&amp;')
		.replace(/</g, '&lt;')
		.replace(/>/g, '&gt;')
		.replace(/ - /g, ' – '); // the README's spaced hyphen is a dash
}

function sentences(hidden) {
	const out = [];
	let from = 0;
	const re = /([.!?])(["”)]?)\s+(?=[A-Z“"(*\u0000])/g;
	for (let m; (m = re.exec(hidden)); ) {
		const before = hidden.slice(from, m.index);
		if (m[1] === '.' && ABBREVIATIONS.test(before)) continue;
		out.push(hidden.slice(from, m.index + m[1].length + m[2].length));
		from = re.lastIndex;
	}
	out.push(hidden.slice(from));
	return out.filter((s) => s.trim());
}

/** A row's text as paragraphs of a few sentences each. */
function paragraphs(text) {
	const { hidden, restore } = protectCode(text);
	const paras = [];
	let current = '';
	for (const sentence of sentences(plain(hidden))) {
		current = current ? `${current} ${sentence}` : sentence;
		if (current.length >= 320) {
			paras.push(current);
			current = '';
		}
	}
	if (current) {
		// A short last sentence stays with the paragraph before it.
		if (paras.length && current.length < 90) paras[paras.length - 1] += ` ${current}`;
		else paras.push(current);
	}
	return paras.map((p) => {
		const s = restore(p).trim();
		// End each task's text as a sentence ends; the table's cells mostly did not.
		return s;
	});
}

const finish = (para) => (/[.!?:)”"`*|]$/.test(para) ? para : `${para}.`);

// ---------------------------------------------------------------------------------------
// Writing pages, never over one taken over by hand

const written = [];
const kept = [];

// Topics rewritten by hand as other pages: their rows live on there, so the topic's own
// page is never written again.
const REPLACED = {
	'architecture/stairs-ramps-railings.md': ['architecture/stairs.md', 'architecture/ramps.md', 'architecture/railings.md'],
};

function write(rel, content) {
	if (REPLACED[rel]) {
		kept.push(`${rel} (now ${REPLACED[rel].join(', ')})`);
		return;
	}
	const file = path.join(docs, rel);
	if (fs.existsSync(file) && !fs.readFileSync(file, 'utf8').includes(GENERATED)) {
		kept.push(rel);
		return;
	}
	fs.mkdirSync(path.dirname(file), { recursive: true });
	fs.writeFileSync(file, content.replace(/\n{3,}/g, '\n\n'));
	written.push(rel);
}

const yaml = (s) => JSON.stringify(s);
const jsx = (s) => `{${JSON.stringify(s)}}`;

function frontmatter({ title, description, order, label }) {
	const out = ['---', `title: ${yaml(title)}`];
	if (description) out.push(`description: ${yaml(description)}`);
	if (order !== undefined || label) {
		out.push('sidebar:');
		if (label) out.push(`  label: ${yaml(label)}`);
		if (order !== undefined) out.push(`  order: ${order}`);
	}
	out.push('---', '');
	return out.join('\n');
}

// ---------------------------------------------------------------------------------------
// Sorting the tasks into topics

const { rows, after } = readTasks();
const runStarts = new Map(RUNS);
const unknown = [...runStarts.keys(), ...Object.keys(ONE_OFFS)].filter((t) => !rows.some((r) => r.title === t));
if (unknown.length) throw new Error(`Markers no longer in the README:\n  ${unknown.join('\n  ')}`);
if (rows[0].title !== RUNS[0][0]) throw new Error(`The table now starts with "${rows[0].title}"`);

const topicKeys = new Set(AREAS.flatMap((a) => a.topics.map(([slug]) => `${a.dir}/${slug}`)));
for (const key of [...runStarts.values(), ...Object.values(ONE_OFFS)])
	if (!topicKeys.has(key)) throw new Error(`No topic "${key}"`);

const byTopic = new Map([...topicKeys].map((k) => [k, []]));
let run;
for (const row of rows) {
	run = runStarts.get(row.title) ?? run;
	byTopic.get(ONE_OFFS[row.title] ?? run).push(row);
}

// What follows the table: the options bar, then how detail level draws walls.
const afterText = after.join('\n').trim().replace(/ \(spec §[\d.]+\)/g, '');
const [optionsBar, detailLevel] = afterText.split(/^### Detail level\s*$/m).map((s) => s.trim());
const EXTRA = {
	'architecture/walls': [['What the options bar sets for a wall', optionsBar]],
	'views/view-control': [['How each detail level draws a wall', detailLevel]],
};

// ---------------------------------------------------------------------------------------
// Topic pages

for (const area of AREAS) {
	area.topics.forEach(([slug, title, description], i) => {
		const key = `${area.dir}/${slug}`;
		const tasks = byTopic.get(key);
		if (!tasks.length) throw new Error(`No tasks fell in ${key}`);
		const body = [];
		for (const task of tasks) body.push(`## ${task.title}`, '', ...paragraphs(task.text).map(finish).flatMap((p) => [p, '']));
		for (const [heading, markdown] of EXTRA[key] ?? []) body.push(`## ${heading}`, '', escapeProse(markdown), '');
		write(
			`${key}.md`,
			frontmatter({ title, description, order: (area.first ?? 1) + i }) +
				`${MD_MARK}\n\n${description} ${tasks.length === 1 ? 'One task' : `${tasks.length} tasks`} on this page. Pick one from the list on the right, or search with **Ctrl+K**.\n\n` +
				body.join('\n'),
		);
	});
}

// ---------------------------------------------------------------------------------------
// The pages as they now are on disk - generated or written by hand - read back for the overviews and the A to Z

/** A heading's text as Starlight reads it for its id: no links, emphasis or code marks. */
function plainHeading(s) {
	return s
		.replace(/\[([^\]]*)\]\([^)]*\)/g, '$1')
		.replace(/\*\*|__|`/g, '')
		.replace(/(^|\s)\*(\S[^*]*)\*/g, '$1$2')
		.replace(/&lt;/g, '<')
		.replace(/&gt;/g, '>')
		.replace(/&amp;/g, '&')
		.trim();
}

/** A page's title, description, sidebar order and headings - with the ids Starlight gives them. */
function readPage(file) {
	const text = fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n');
	const head = /^---\n([\s\S]*?)\n---\n/.exec(text);
	const matter = head ? head[1] : '';
	const value = (key) => {
		const raw = new RegExp(`^${key}:\\s*(.*)$`, 'm').exec(matter)?.[1]?.trim();
		if (!raw) return undefined;
		return raw.startsWith('"') ? JSON.parse(raw) : raw.replace(/^'(.*)'$/, '$1');
	};
	const slugger = new GithubSlugger();
	const headings = [];
	let fenced = false;
	for (const line of (head ? text.slice(head[0].length) : text).split('\n')) {
		if (/^\s*(```|~~~)/.test(line)) fenced = !fenced;
		const heading = !fenced && /^(#{1,6})\s+(.+?)\s*#*\s*$/.exec(line);
		if (!heading) continue;
		const plain = plainHeading(heading[2]);
		headings.push({ level: heading[1].length, text: plain, id: slugger.slug(plain) });
	}
	return {
		title: value('title'),
		description: value('description') ?? '',
		order: Number(/^\s+order:\s*(-?[\d.]+)/m.exec(matter)?.[1] ?? 999),
		headings,
	};
}

/** Every page in an area's folder but its overview, in the sidebar's order. */
function pagesOf(dir) {
	const folder = path.join(docs, dir);
	return fs
		.readdirSync(folder)
		.filter((name) => /\.mdx?$/.test(name) && !/^index\.mdx?$/.test(name))
		.map((name) => ({ slug: name.replace(/\.mdx?$/, ''), ...readPage(path.join(folder, name)) }))
		.sort((a, b) => a.order - b.order || a.title.localeCompare(b.title));
}

// Every task, for the A to Z and the counts: a page's tasks are its ### headings where it has them
// (a page written by hand groups its tasks under ## headings), or else its ## headings. The tours of
// the app are read start to finish rather than looked up, so they are left out.
const TOURS = new Set(['getting-started/install', 'getting-started/first-project', 'getting-started/workspace']);
const NOT_TASKS = /^(see also|related|what next)$/i;
const index = [];
for (const area of AREAS) {
	area.pages = pagesOf(area.dir);
	area.counts = {};
	for (const page of area.pages) {
		const key = `${area.dir}/${page.slug}`;
		if (TOURS.has(key)) continue;
		const level = page.headings.some((h) => h.level === 3) ? 3 : 2;
		const tasks = page.headings.filter((h) => h.level === level && !NOT_TASKS.test(h.text));
		area.counts[page.slug] = tasks.length;
		for (const task of tasks) index.push({ title: task.text, href: `/${key}/#${task.id}`, topic: page.title });
	}
}

// ---------------------------------------------------------------------------------------
// Area overviews, the documentation home and the A to Z

const IMPORTS = "import { Card, CardGrid, LinkCard } from '@astrojs/starlight/components';";
const taskCount = (area) => Object.values(area.counts).reduce((a, b) => a + b, 0);

for (const area of AREAS) {
	const cards = area.pages.map((page) => {
		const count = area.counts[page.slug];
		const description = count ? `${page.description} (${count})` : page.description;
		return `\t<LinkCard title=${jsx(page.title)} description=${jsx(description)} href=${jsx(`/${area.dir}/${page.slug}/`)} />`;
	});
	write(
		`${area.dir}/index.mdx`,
		frontmatter({ title: area.title, description: area.blurb, order: 0, label: 'Overview' }) +
			`${MDX_MARK}\n\n${IMPORTS}\n\n${area.blurb} The number after each topic is how many tasks it covers.\n\n<CardGrid>\n${cards.join('\n')}\n</CardGrid>\n`,
	);
}

const total = index.length;
const areaCards = AREAS.map((a) => {
	const topics = Object.keys(a.counts).length;
	return `\t<LinkCard title=${jsx(a.title)} description=${jsx(`${a.blurb} ${taskCount(a)} tasks in ${topics} ${topics === 1 ? 'topic' : 'topics'}.`)} href=${jsx(`/${a.dir}/`)} />`;
});
areaCards.push(
	`\t<LinkCard title="For developers" description="Building the app from source, how the code is put together, and the project file." href="/developers/" />`,
);
write(
	'documentation.mdx',
	frontmatter({ title: 'Documentation', description: `How to do each of the ${total} tasks the app knows, area by area.` }) +
		`${MDX_MARK}

${IMPORTS}

Each page below covers one part of the work (walls, roofs, foundations, sheets) and
explains every task in it under its own heading, in the words the app itself uses: the
ribbon tab, the button, the key. There are ${total} tasks in all. If you know what you are
looking for, search with **Ctrl+K**, or look it up in [every task, A to Z](/tasks/).

## New here

<CardGrid>
	<LinkCard title="Install" description="What the app needs and what the installer puts in." href="/getting-started/install/" />
	<LinkCard title="Your first project" description="Walls, a door, a window, a floor, a roof, a section and a sheet, in that order." href="/getting-started/first-project/" />
	<LinkCard title="The workspace" description="The ribbon, Properties, the project browser and the views." href="/getting-started/workspace/" />
</CardGrid>

## By area

<CardGrid>
${areaCards.join('\n')}
</CardGrid>
`,
);

const letters = new Map();
for (const task of [...index].sort((a, b) => a.title.localeCompare(b.title, 'en', { sensitivity: 'base', numeric: true }))) {
	const letter = /^[A-Za-z]/.test(task.title) ? task.title[0].toUpperCase() : '#';
	if (!letters.has(letter)) letters.set(letter, []);
	letters.get(letter).push(task);
}
write(
	'tasks.md',
	frontmatter({ title: 'Every task, A to Z', description: `All ${total} tasks in the documentation, by name.` }) +
		`${MD_MARK}\n\nEvery task in the documentation by name, with the page it is on.\n\n` +
		[...letters]
			.map(([letter, tasks]) => `## ${letter}\n\n${tasks.map((t) => `- [${escapeLinkText(t.title)}](${t.href}) – ${t.topic}`).join('\n')}\n`)
			.join('\n'),
);

function escapeLinkText(s) {
	return s.replace(/[[\]]/g, '\\$&').replace(/</g, '&lt;');
}

// ---------------------------------------------------------------------------------------
// The developer pages, from the README's own sections

/** Prose made safe for Markdown: `<` outside code and fences, and links into the repo. */
function escapeProse(markdown) {
	let fenced = false;
	return markdown
		.split('\n')
		.map((line) => {
			if (/^```/.test(line)) {
				fenced = !fenced;
				return line;
			}
			if (fenced) return line;
			const { hidden, restore } = protectCode(line);
			// A link to a file in the repository means nothing on the website: keep its name.
			const unlinked = hidden.replace(/\[([^\]]+)\]\((?!https?:)[^)]+\)/g, '$1');
			return restore(unlinked.replace(/</g, '&lt;'));
		})
		.join('\n');
}

/** A README section, its ### headings raised to ## for the page. */
function section(heading) {
	return escapeProse(
		sectionLines(heading)
			.map((l) => l.replace(/^### /, '## '))
			.join('\n')
			.trim(),
	);
}

const DEVELOPER_PAGES = [
	['building-and-releasing', 'Building and releasing', 'Build and run the app from source, the tests, Smart App Control, and making the installer.', () => section('## Running it')],
	[
		'code-structure',
		'How the code is put together',
		"The solution's projects, and the ideas the model is built on.",
		() => `## The projects\n\n${section('## Projects')}\n\n## How the model is put together\n\n${section('## How the model is put together')}`,
	],
	['project-files', 'The project file', 'What a .bimx file is, how it is read, and how undo works.', () => section('## Project files')],
];

DEVELOPER_PAGES.forEach(([slug, title, description, body], i) =>
	write(
		`developers/${slug}.md`,
		frontmatter({ title, description, order: i + 1 }) +
			`${MD_MARK}\n\n:::note\nThis part is for people working on the app's code. To use the app, start at [Getting started](/getting-started/).\n:::\n\n${body()}\n`,
	),
);
write(
	'developers/index.mdx',
	frontmatter({ title: 'For developers', description: 'Building the app from source, how the code is put together, and the project file.', order: 0, label: 'Overview' }) +
		`${MDX_MARK}\n\n${IMPORTS}\n\nThe app is written in C# on .NET 10 with WPF, and built and run from VS Code.\n\n<CardGrid>\n${DEVELOPER_PAGES.map(
			([slug, title, description]) => `\t<LinkCard title=${jsx(title)} description=${jsx(description)} href=${jsx(`/developers/${slug}/`)} />`,
		).join('\n')}\n</CardGrid>\n`,
);

// ---------------------------------------------------------------------------------------

console.log(`${rows.length} tasks in ${topicKeys.size} topics; wrote ${written.length} pages.`);
if (kept.length) console.log(`Left as edited by hand: ${kept.join(', ')}`);
