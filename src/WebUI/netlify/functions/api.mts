import type { Config, Context } from '@netlify/functions';

const ALLOWED_METHODS = new Set(['GET', 'HEAD', 'POST', 'PUT', 'PATCH', 'DELETE', 'OPTIONS']);
const HOP_BY_HOP_AND_FORWARDING = [
  'connection',
  'keep-alive',
  'te',
  'trailer',
  'upgrade',
  'x-forwarded-for',
  'forwarded',
  'x-real-ip',
  'x-internal-proxy-key'
];

export default async (req: Request, context: Context) => {
  if (!ALLOWED_METHODS.has(req.method)) {
    return new Response('Method not allowed', { status: 405 });
  }

  const backendUrl = process.env.BACKEND_URL;
  const proxySecret = process.env.PROXY_SECRET;

  if (!backendUrl || !proxySecret) {
    console.error('Missing BACKEND_URL or PROXY_SECRET');
    return new Response('Proxy is not configured', { status: 500 });
  }

  const incomingUrl = new URL(req.url);
  const targetUrl = new URL(
    incomingUrl.pathname + incomingUrl.search,
    backendUrl
  );

  const headers = new Headers(req.headers);

  headers.delete('host');
  headers.delete('content-length');
  headers.delete('accept-encoding');
  headers.delete('x-client-ip');
  for (const name of HOP_BY_HOP_AND_FORWARDING) {
    headers.delete(name);
  }

  headers.set('x-client-ip', context.ip);
  headers.set('x-forwarded-host', incomingUrl.host);
  headers.set('x-forwarded-proto', incomingUrl.protocol.replace(':', ''));
  headers.set('X-Internal-Proxy-Key', proxySecret);

  const body =
    req.method === 'GET' || req.method === 'HEAD'
      ? undefined
      : await req.arrayBuffer();

  try {
    const response = await fetch(targetUrl, {
      method: req.method,
      headers,
      body,
      redirect: 'manual',
      signal: AbortSignal.timeout(25_000),
    });

    const responseHeaders = new Headers(response.headers);
    responseHeaders.delete('content-encoding');
    responseHeaders.delete('transfer-encoding');
    responseHeaders.delete('content-length');
    responseHeaders.delete('server');

    return new Response(response.body, {
      status: response.status,
      headers: responseHeaders,
    });
  } catch (err: unknown) {
    console.error('Proxy fetch failed:', {
      target: targetUrl.toString(),
      message: err instanceof Error ? err.message : String(err),
      cause: err instanceof Error && err.cause ? String(err.cause) : undefined,
    });

    return new Response(
      JSON.stringify({ error: 'Upstream request failed' }),
      { status: 502, headers: { 'content-type': 'application/json' } }
    );
  }
};

export const config: Config = {
   path: ['/api/*', '/signin-oidc', '/signout-callback-oidc'],
};
