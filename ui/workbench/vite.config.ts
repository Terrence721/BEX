// cspell:ignore ASPNETCORE
// Dev server proxies /api to the StrategyEngine.Api. When the API has no
// launchSettings, `dotnet run` listens on http://localhost:5000 — point the
// proxy target at it. The TCA tab hits the Analytics.Api instead; run it on
// 5001 (for example, set the ASP.NET Core URLs environment variable to
// http://localhost:5001 when running dotnet in src/Analytics/Analytics.Api)
// and the /api/analytics proxy reaches it.
// Same-origin requests in build mode rely on the gateway serving both
// (design doc: "one React SPA behind the internal gateway").
export default {
  server: {
    port: 5173,
    proxy: {
      // More specific first: /api/analytics routes to the Analytics.Api on 5001.
      '/api/analytics': {
        target: 'http://localhost:5001',
        changeOrigin: true,
      },
      '/api': {
        target: 'http://localhost:5000',
        changeOrigin: true,
      },
    },
  },
};
