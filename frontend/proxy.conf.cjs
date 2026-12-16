const port = Number(process.env.DOGFINDER_API_PORT ?? '5255');
if (!Number.isInteger(port) || port < 1 || port > 65535) {
  throw new Error('DOGFINDER_API_PORT must be a valid TCP port.');
}

module.exports = {
  '^/api(?:/|[?]|$)': {
    target: `http://127.0.0.1:${port}`,
    bypass(request) {
      // Vite ends blocked requests locally with 404.
      if (request.method !== 'GET' && request.method !== 'HEAD') {
        return false;
      }
    },
  },
};
