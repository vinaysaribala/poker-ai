import { readFile, readdir } from 'node:fs/promises'
import { join } from 'node:path'
import { text } from 'node:stream/consumers'
import { chromium, expect, devices } from '@playwright/test'
import { createServer } from 'vite'

// The integration test owns Kestrel, the disposable database and this private mailbox.
const { api, mailbox, owner, applicant, group, game, participantId } = JSON.parse(await text(process.stdin))
const target = new URL(api).origin
const server = await createServer({
  logLevel: 'silent',
  server: {
    host: '127.0.0.1', port: 0,
    proxy: { '/api': target, '/hubs': { target, ws: true } },
  },
})
let browser
let step = 'launch'

async function session(token, options) {
  const context = await browser.newContext({ ...options, baseURL: server.resolvedUrls.local[0] })
  const page = await context.newPage()
  page.setDefaultTimeout(20000)
  // Only the external identity client is substituted. Kestrel validates each signed test JWT.
  await page.route('**/src/auth/authConfig.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: 'export function readAuthConfig() { return { valid: true, config: { apiScope: "local" } } }',
  }))
  await page.route('**/src/auth/authClient.ts*', route => route.fulfill({
    contentType: 'text/javascript',
    body: `export async function getAuthSession() {
      return { signedIn: true, syncing: false, accountKey: "local",
        getAccessToken: async () => ${JSON.stringify(token)},
        subscribe: listener => { listener(); return () => {} } }
    }`,
  }))
  return page
}

async function message(purpose) {
  let token
  await expect.poll(async () => {
    for (const file of await readdir(mailbox)) {
      try {
        const mail = JSON.parse(await readFile(join(mailbox, file), 'utf8'))
        if (mail.Purpose === purpose) token = mail.Token
      } catch (error) {
        if (!(error instanceof SyntaxError)) throw error // capture may still be writing
      }
    }
    return Boolean(token)
  }, { timeout: 10000 }).toBe(true)
  return token
}

const button = (page, name) => page.getByRole('button', { name, exact: true })
async function access(page, resource, status) {
  const response = await page.request.get('/api/v1/groups/' + group + '/' + resource, {
    headers: { Authorization: 'Bearer ' + applicant },
  })
  expect(response.status()).toBe(status)
}

try {
  await server.listen()
  browser = await chromium.launch()
  const manager = await session(owner, devices['Desktop Chrome'])
  const player = await session(applicant, devices['Pixel 7'])
  step = 'record historical reversal and replacement purchase'
  const path = `/api/v1/groups/${group}/games/${game}`
  const command = (page, token, resource, key, data) => page.request.post(path + resource, {
    headers: { Authorization: 'Bearer ' + token, 'Idempotency-Key': key },
    data: { participantId, ...data },
  })
  const purchase = async expectedVersion => {
    const response = await command(manager, owner, '/buy-ins', 'purchase-' + expectedVersion,
      { halves: 2, expectedVersion })
    expect(response.ok()).toBe(true)
    return response.json()
  }
  const first = await purchase(1)
  const correction = await command(manager, owner, '/reversals', 'owner-correction', {
    originalEntryId: first.entryId, expectedVersion: first.version, reason: 'Synthetic recount',
  })
  expect(correction.ok()).toBe(true)
  const replacement = await purchase((await correction.json()).version)
  step = 'enable owner approval'
  await manager.goto('/groups')
  const policy = manager.getByLabel('Require approval for email membership')
  await policy.click()
  await expect(policy).toBeChecked()
  step = 'queue invitation'
  const email = 'applicant@example.invalid'
  await manager.getByLabel('Synthetic invitation email').fill(email)
  await button(manager, 'Create local invitation').click()
  const invitation = await message('invitation')
  step = 'redeem invitation'
  await player.goto('/invitations')
  await player.getByLabel('Invitation token').fill(invitation)
  await button(player, 'Accept invitation').click()
  await expect(player.getByText(/Email verification required/)).toBeVisible()
  await access(player, 'access', 404)
  step = 'verify mailbox proof'
  await player.getByLabel('Email proof token').fill(await message('email-proof'))
  await button(player, 'Verify invitation email').click()
  await expect(player.getByText(/Request submitted/)).toBeVisible()
  await access(player, 'access', 404)
  step = 'approve membership'
  await button(manager, 'Refresh invitations').click()
  await button(manager, 'Approve request').click()
  await expect(manager.getByText('Request approved.', { exact: true })).toBeVisible()
  await access(player, 'access', 200)
  await access(player, 'games/' + game, 404)
  step = 'reject replay'
  await player.reload()
  await player.getByLabel('Invitation token').fill(invitation)
  await button(player, 'Accept invitation').click()
  await expect(player.getByText(/Invitation unavailable/)).toBeVisible()

  step = 'configure unlinked profile'
  await button(manager, 'Manage profile claims').click()
  await button(manager, 'Create group code').click()
  const code = await manager.getByLabel('Current group code').inputValue()
  await manager.getByLabel('Unlinked profile').click()
  await manager.getByRole('option', { name: /Synthetic expense participant/ }).click()
  await manager.getByLabel('Claim email').fill(email)
  await manager.getByLabel(/Replace both contacts/).check()
  await button(manager, 'Save profile contacts').click()
  await expect(manager.getByText(/Profile contacts updated/)).toBeVisible()
  step = 'verify profile contact'
  await player.goto('/groups')
  await button(player, 'Claim a profile').click()
  await player.getByLabel('Group claim code').fill(code)
  await player.getByLabel('Profile email or mobile').fill(email)
  await button(player, 'Get verification code').click()
  await player.getByLabel('Claim proof token').fill(await message('ProfileClaim'))
  await button(player, 'Verify and request access').click()
  await expect(player.getByText(/Contact verified/)).toBeVisible()
  await access(player, 'games/' + game, 404)
  step = 'approve historical access'
  await button(manager, 'Refresh profile claims').click()
  const approve = button(manager, 'Approve profile claim')
  await expect(approve).toBeDisabled()
  await manager.getByLabel(/I confirmed the applicant/).check()
  await approve.click()
  await expect(manager.getByText('Profile claim approved.')).toBeVisible()
  await access(player, 'games/' + game, 200)
  step = 'read reversal history as linked player'
  await player.goto('/games/immediate')
  await player.getByLabel('Game section').click()
  await player.getByRole('option', { name: 'Reversals' }).click()
  await expect(player.getByText(/Synthetic recount/)).toBeVisible()
  await expect(button(player, 'Reverse entry')).toHaveCount(0)
  step = 'deny direct player reversal without changing history'
  const history = async () => {
    const response = await manager.request.get(path + '/reversals', {
      headers: { Authorization: 'Bearer ' + owner },
    })
    expect(response.ok()).toBe(true)
    return response.json()
  }
  const before = await history()
  expect(before.entries.some(entry => entry.entryId === replacement.entryId)).toBe(true)
  const denied = await command(player, applicant, '/reversals', 'player-correction', {
    originalEntryId: replacement.entryId, expectedVersion: before.version, reason: 'Unauthorized correction',
  })
  expect([403, 404]).toContain(denied.status())
  expect(await history()).toEqual(before)
} catch (error) {
  // Playwright call logs can include the value of a password field.
  const location = error.stack?.match(/auth-03-browser\.mjs:\d+/)?.[0] ?? ''
  console.error('AUTH-03 failed at', step, location, error.name)
  process.exitCode = 1
} finally {
  await browser?.close()
  await server.close()
}
