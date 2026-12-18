const authPosts = new Set(['/api/auth/register', '/api/auth/login', '/api/auth/logout', '/api/auth/apple/callback']);

const port = Number(process.env.DOGFINDER_API_PORT ?? '5255');
if (!Number.isInteger(port) || port < 1 || port > 65535) {
  throw new Error('DOGFINDER_API_PORT must be a valid TCP port.');
}

module.exports = {
  '^/api(?:/|[?]|$)': {
    target: `http://127.0.0.1:${port}`,
    bypass(request) {
      // Vite ends blocked requests locally with 404.
      const path = new URL(request.url, 'http://localhost').pathname;
      const permittedPost = request.method === 'POST' && authPosts.has(path);
      if (request.method !== 'GET' && request.method !== 'HEAD' && !permittedPost) {
        return false;
      }
    },
  },
};
