// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },
  modules: ['@nuxt/eslint'],
  // Fonts are self-hosted from npm packages (no request to Google Fonts from visitors' browsers).
  css: [
    '@fontsource-variable/outfit',
    '@fontsource/barlow-condensed/600.css',
    '@fontsource/barlow-condensed/700.css',
    '@fontsource/barlow-condensed/800.css',
    // ~~ is the project root; in Nuxt 4, ~ is the app/ folder and this file sits outside it.
    '~~/assets/css/main.css',
  ],
  runtimeConfig: {
    // Server-only. Empty means SSR uses the public URL, as in local development.
    apiInternalBaseUrl: '',
    public: {
      apiBaseUrl: process.env.NUXT_PUBLIC_API_BASE_URL || 'http://localhost:5135',
    },
  },
  app: {
    head: {
      title: 'Grassroots Football Development Platform',
      meta: [
        { name: 'description', content: 'Grassroots football development platform for academy operations and player development.' },
        { name: 'viewport', content: 'width=device-width, initial-scale=1' },
      ],
    },
  },
})
