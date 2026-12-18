import { describe, expect, it } from 'vitest'
import { readAuthConfig } from './authConfig'

const env = {
  VITE_ENTRA_CLIENT_ID: '11111111-2222-3333-4444-555555555555',
  VITE_ENTRA_TENANT_ID: 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
  VITE_ENTRA_SUBDOMAIN: 'exampletest',
}

describe('local identity configuration', () => {
  it('pins authority to the configured customer tenant and callback to localhost', () => {
    const result = readAuthConfig(env, 'http://localhost:5173')
    expect(result).toEqual({
      valid: true,
      config: {
        clientId: env.VITE_ENTRA_CLIENT_ID,
        tenantId: env.VITE_ENTRA_TENANT_ID,
        authority: 'https://exampletest.ciamlogin.com/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee',
        redirectUri: 'http://localhost:5173/auth/callback',
      },
    })
  })

  it('blocks absent or malformed identifiers without disclosing their values', () => {
    for (const invalid of [
      {},
      { ...env, VITE_ENTRA_CLIENT_ID: 'not-a-client-id' },
      { ...env, VITE_ENTRA_TENANT_ID: '' },
      { ...env, VITE_ENTRA_SUBDOMAIN: 'exampletest.attacker.invalid/path' },
    ]) {
      expect(readAuthConfig(invalid, 'http://localhost:5173')).toMatchObject({ valid: false })
    }
  })

  it('blocks unregistered ports, loopback aliases and nonlocal deployments', () => {
    for (const origin of [
      'http://127.0.0.1:5173',
      'http://localhost:4173',
      'https://example.invalid',
      'http://localhost:5173.attacker.invalid',
    ]) {
      expect(readAuthConfig(env, origin)).toMatchObject({ valid: false })
    }
  })
})
