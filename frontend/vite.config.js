import { defineConfig } from 'vite';
const apiOrigin = process.env.CVFLOW_API_ORIGIN ?? 'http://127.0.0.1:5067';
if (apiOrigin && !/^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/.test(apiOrigin)) {
  throw new Error('CVFLOW_API_ORIGIN must be a local API origin without credentials or paths.');
}
export default defineConfig({
  server: { proxy: apiOrigin ? { '/api': { target: apiOrigin, secure: true } } : undefined },
  build: { sourcemap: false },
});

