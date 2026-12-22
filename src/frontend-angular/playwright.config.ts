import { defineConfig } from '@playwright/test'

/** Browser tests of what pure rules cannot prove: session, offline ticks, a page left open. They run on the production build. */
export default defineConfig({
  testDir: 'e2e',
  outputDir: 'dist/e2e-results',
  forbidOnly: Boolean(process.env['CI']),
  reporter: 'list',
  use: {
    baseURL: 'http://localhost:4310',
    serviceWorkers: 'block',
    timezoneId: 'Europe/Paris',
    locale: 'fr-FR',
  },
  webServer: { stderr: 'ignore', command: 'python3 -m http.server 4310 --directory dist/browser', port: 4310, reuseExistingServer: !process.env['CI'] },
})
