// Dev server proxies /api to the StrategyEngine.Api. When the API has no
// launchSettings, `dotnet run` listens on http://localhost:5000 — point the
// proxy target at it. Same-origin requests in build mode rely on the gateway
// serving both (design doc: "one React SPA behind the internal gateway").
export default {
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5000',
        changeOrigin: true,
      },
    },
  },
};
