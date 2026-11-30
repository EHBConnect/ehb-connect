const { env } = require('process');

const target = env.ASPNETCORE_HTTPS_PORT ? `https://localhost:${env.ASPNETCORE_HTTPS_PORT}` :
  env.ASPNETCORE_URLS ? env.ASPNETCORE_URLS.split(';')[0] : 'https://localhost:7065';

const PROXY_CONFIG = [
  {
    context: [
      "/weatherforecast",
      //Whenever a request starts with /api, the frontend forwards it to the real backend.
      "/api",
    ],
    target,
    secure: false
  }
]

module.exports = PROXY_CONFIG;
