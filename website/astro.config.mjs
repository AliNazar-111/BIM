// @ts-check
import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';

// The product's name in one place, while it is still being chosen.
const NAME = 'BIMDesigner';

/** A sidebar group listing a folder of pages, in their `sidebar.order`. */
const area = (label, directory, collapsed = true) => ({
	label,
	collapsed,
	items: [{ autogenerate: { directory } }],
});

// https://astro.build/config
export default defineConfig({
	integrations: [
		starlight({
			title: NAME,
			description:
				'Building design software for Windows: one model of the building, drawn, scheduled, checked and handed over from the same place.',
			logo: { src: './src/assets/app-icon.png', alt: `${NAME} icon` },
			favicon: '/favicon.ico',
			customCss: ['./src/styles/custom.css'],
			components: {
				// Features, Download and Documentation in the header, before the theme switch.
				SocialIcons: './src/components/HeaderLinks.astro',
			},
			lastUpdated: false,
			pagination: true,
			tableOfContents: { minHeadingLevel: 2, maxHeadingLevel: 3 },
			sidebar: [
				{ label: 'Documentation home', slug: 'documentation' },
				area('Getting started', 'getting-started', false),
				area('Architecture', 'architecture'),
				area('Structure', 'structure'),
				area('Building services', 'services'),
				area('Site', 'site'),
				area('Regulations and checks', 'regulations'),
				area('Drawings and views', 'views'),
				area('Visualisation', 'visualise'),
				area('Coordination and handover', 'coordination'),
				area('Working together', 'collaboration'),
				area('For developers', 'developers'),
			],
		}),
	],
});
