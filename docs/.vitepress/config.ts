import { readdirSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vitepress'
import llmstxt from 'vitepress-plugin-llms'

// docs/ also holds engineering notes (maintenance, audits, measurements) that are read on GitHub. The site is the
// home page, the guide and the playground; every other top-level page stays out of it.
const sitePages = new Set(['index.md', 'playground.md'])
const engineeringPages = readdirSync(fileURLToPath(new URL('..', import.meta.url)))
  .filter(name => name.endsWith('.md') && !sitePages.has(name))

export default defineConfig({
  title: 'Jint.TypeScript',
  description: 'TypeScript scripting for .NET applications, parsed natively in C# and run with Jint',
  base: '/',
  ignoreDeadLinks: true,
  srcExclude: [...engineeringPages, 'audits/**'],
  vite: {
    plugins: [
      llmstxt({
        title: 'Jint.TypeScript Documentation',
        ignoreFiles: ['node_modules/**', '.vitepress/**', 'playground.md', ...engineeringPages]
      })
    ]
  },
  head: [
    ['link', { rel: 'icon', href: 'https://raw.githubusercontent.com/FoundatioFx/Foundatio/main/media/foundatio-icon.png', type: 'image/png' }],
    ['meta', { name: 'theme-color', content: '#3c8772' }]
  ],
  themeConfig: {
    logo: {
      light: 'https://raw.githubusercontent.com/FoundatioFx/Foundatio/master/media/foundatio.svg',
      dark: 'https://raw.githubusercontent.com/FoundatioFx/Foundatio/master/media/foundatio-dark-bg.svg'
    },
    siteTitle: 'Jint.TypeScript',
    nav: [
      { text: 'Guide', link: '/guide/what-is-jint-typescript' },
      { text: 'Playground', link: '/playground' },
      { text: 'Workflows', link: 'https://workflow.foundatio.dev' },
      { text: 'GitHub', link: 'https://github.com/FoundatioFx/Jint.TypeScript' }
    ],
    sidebar: {
      '/guide/': [
        {
          text: 'Introduction',
          items: [
            { text: 'What is Jint.TypeScript?', link: '/guide/what-is-jint-typescript' },
            { text: 'Getting Started', link: '/guide/getting-started' },
            { text: 'Playground', link: '/guide/playground' }
          ]
        },
        {
          text: 'Writing Scripts',
          items: [
            { text: 'Modules', link: '/guide/modules' },
            { text: 'JSDoc Migration', link: '/guide/jsdoc-migration' },
            { text: 'Limits and Diagnostics', link: '/guide/limits-and-diagnostics' }
          ]
        },
        {
          text: 'Syntax',
          items: [
            { text: 'Supported Syntax', link: '/guide/supported-syntax' },
            { text: 'Unsupported Syntax', link: '/guide/unsupported-syntax' }
          ]
        },
        {
          text: 'Engineering',
          items: [
            { text: 'Maintenance', link: 'https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/maintenance.md' },
            { text: 'Performance', link: 'https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/performance.md' },
            { text: 'Acornima Comparison', link: 'https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/acornima-comparison.md' },
            { text: 'CI Packages', link: 'https://github.com/FoundatioFx/Jint.TypeScript/blob/main/docs/ci-packages.md' }
          ]
        },
        {
          text: 'Related Projects',
          items: [
            { text: 'Jint', link: 'https://github.com/sebastienros/jint' },
            { text: 'Jint.Workflows', link: 'https://workflow.foundatio.dev' },
            { text: 'Foundatio', link: 'https://foundatio.dev' }
          ]
        }
      ]
    },
    socialLinks: [
      { icon: 'github', link: 'https://github.com/FoundatioFx/Jint.TypeScript' },
      { icon: 'discord', link: 'https://discord.gg/6HxgFCx' }
    ],
    footer: {
      message: 'Released under the Apache-2.0 License.',
      copyright: 'Copyright © 2026 Foundatio'
    },
    editLink: {
      pattern: 'https://github.com/FoundatioFx/Jint.TypeScript/edit/main/docs/:path'
    },
    search: {
      provider: 'local'
    }
  }
})
