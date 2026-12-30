import type { AuthSession } from '../auth/authClient'

export async function invitationRequest<T>(
  session: AuthSession, path: string, method = 'GET', body?: object,
  signal?: AbortSignal,
): Promise<T> {
  const accountKey = session.accountKey
  if (!session.signedIn || session.syncing || signal?.aborted)
    throw new Error('The identity session changed. Reopen invitations after signing in.')
  const token = await session.getAccessToken()
  if (!session.signedIn || session.syncing || session.accountKey !== accountKey || signal?.aborted)
    throw new Error('The identity session changed. Reopen invitations after signing in.')
  const response = await fetch(path, {
    method,
    headers: {
      Authorization: `Bearer ${token}`,
      ...(body ? { 'Content-Type': 'application/json' } : {}),
    },
    body: body ? JSON.stringify(body) : undefined,
    cache: 'no-store',
    signal,
  })
  if (!response.ok) {
    if (path.includes('/ownership-transfers')) {
      const message = response.status === 503
        ? 'Local ownership transfer testing is disabled. Verified account access has not been validated.'
        : response.status === 409
          ? 'The transfer is no longer current. Refresh ownership transfers.'
          : response.status === 429
            ? 'Too many requests. Wait before trying again.'
            : 'Could not complete the ownership transfer. Check your access and retry.'
      throw new Error(message)
    }
    if (path.includes('/claims') && response.status !== 503) {
      const message = response.status === 400
        ? 'Check the group code, synthetic contact format and verification details.'
        : response.status === 409
          ? 'The claim or profile changed. Refresh the claims before trying again.'
          : response.status === 429
            ? 'Too many attempts. Wait before trying again.'
            : 'Could not complete the claim operation. Check your access and try again.'
      throw new Error(message)
    }
    const message = response.status === 503
      ? 'Local invitation capture is disabled. A production email provider and identity validation are not configured.'
      : response.status === 404
        ? 'Invitation unavailable. It may be invalid, expired, revoked, already used, or belong to another account.'
        : response.status === 409
          ? 'The invitation, profile, or group settings changed, a request already exists, or a limit was reached. Refresh before trying again.'
          : response.status === 429
            ? 'Too many invitation requests. Wait a minute before trying again.'
            : response.status === 400
              ? 'Check the synthetic .invalid email, invitation values, and identity-verification confirmation.'
              : response.status === 401 || response.status === 403
                ? 'Your current account is not authorized for this invitation operation.'
                : 'The invitation service failed. Refresh to check the current state before retrying.'
    throw new Error(message)
  }
  if (response.status === 204) return undefined as T
  const result = await response.json()
  if (!session.signedIn || session.syncing || session.accountKey !== accountKey || signal?.aborted)
    throw new Error('The identity session changed. Sign in and try again.')
  return result
}
