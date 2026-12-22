export type AuthConfig = {
  clientId: string
  tenantId: string
  authority: string
  redirectUri: string
  apiScope?: string
}

type ConfigResult =
  | { valid: true; config: AuthConfig }
  | { valid: false; message: string }

const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

export function readAuthConfig(
  env: Record<string, string | boolean | undefined>,
  origin: string,
): ConfigResult {
  const clientId = String(env.VITE_ENTRA_CLIENT_ID ?? '').trim()
  const tenantId = String(env.VITE_ENTRA_TENANT_ID ?? '').trim()
  const subdomain = String(env.VITE_ENTRA_SUBDOMAIN ?? '').trim()
  const apiScope = String(env.VITE_POKER_API_SCOPE ?? '').trim()

  if (!guid.test(clientId) || !guid.test(tenantId) ||
      !/^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$/i.test(subdomain)) {
    return {
      valid: false,
      message: 'Set VITE_ENTRA_CLIENT_ID, VITE_ENTRA_TENANT_ID and VITE_ENTRA_SUBDOMAIN in web/.env.local, then restart Vite. Use the spike application client ID and customer tenant details, not a secret.',
    }
  }
  if (origin !== 'http://localhost:5173') {
    return {
      valid: false,
      message: 'This local identity spike only runs at http://localhost:5173/sign-in. Start Vite on port 5173 and use localhost, not 127.0.0.1.',
    }
  }
  return {
    valid: true,
    config: {
      clientId,
      tenantId,
      authority: `https://${subdomain.toLowerCase()}.ciamlogin.com/${tenantId}`,
      redirectUri: `${origin}/auth/callback`,
      ...(apiScope ? { apiScope } : {}),
    },
  }
}
