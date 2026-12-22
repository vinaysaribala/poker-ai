import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AuthSession } from '../auth/authClient'

const signalr = vi.hoisted(() => {
  const handlers = new Map<string, (...args: never[]) => unknown>()
  const connection = {
    state: 'Connected',
    on: vi.fn((name: string, handler: (...args: never[]) => unknown) => {
      handlers.set(name, handler)
    }),
    onreconnected: vi.fn((handler: () => unknown) => {
      handlers.set('reconnected', handler)
    }),
    onclose: vi.fn((handler: () => unknown) => {
      handlers.set('close', handler)
    }),
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(true),
  }
  return {
    handlers,
    connection,
    url: '',
    options: undefined as { accessTokenFactory: () => Promise<string> } | undefined,
  }
})

vi.mock('@microsoft/signalr', () => ({
  HubConnectionBuilder: class {
    withUrl(url: string, options: { accessTokenFactory: () => Promise<string> }) {
      signalr.url = url
      signalr.options = options
      return this
    }

    withAutomaticReconnect() { return this }
    configureLogging() { return this }
    build() { return signalr.connection }
  },
  HubConnectionState: { Connected: 'Connected' },
  LogLevel: { Error: 4 },
}))

beforeEach(() => {
  vi.clearAllMocks()
  signalr.handlers.clear()
  signalr.connection.state = 'Connected'
  signalr.connection.invoke.mockResolvedValue(true)
})

describe('realtime synchronization', () => {
  it('joins authorized rooms and resubscribes and refetches after reconnect', async () => {
    const getAccessToken = vi.fn().mockResolvedValue('synthetic-token')
    const refresh = vi.fn().mockResolvedValue(undefined)
    const session = { getAccessToken } as unknown as AuthSession
    const { connectRealtime } = await import('./realtimeClient')

    const client = await connectRealtime(
      session,
      'group-1',
      () => 'game-1',
      refresh,
      vi.fn(),
      vi.fn(),
    )
    await vi.waitFor(() => expect(refresh).toHaveBeenCalledTimes(1))
    expect(signalr.url).toBe('/hubs/realtime')
    await expect(signalr.options?.accessTokenFactory()).resolves.toBe('synthetic-token')
    expect(getAccessToken).toHaveBeenCalledOnce()
    expect(signalr.connection.invoke).toHaveBeenNthCalledWith(1, 'SubscribeGroup', 'group-1')
    expect(signalr.connection.invoke).toHaveBeenNthCalledWith(2, 'SubscribeGame', 'group-1', 'game-1')

    signalr.handlers.get('GroupChanged')?.({
      groupId: 'other-group',
    } as never)
    await Promise.resolve()
    expect(refresh).toHaveBeenCalledTimes(1)
    signalr.handlers.get('GroupChanged')?.({
      groupId: 'group-1',
    } as never)
    await vi.waitFor(() => expect(refresh).toHaveBeenCalledTimes(2))

    const reconnected = signalr.handlers.get('reconnected')
    expect(reconnected).toBeDefined()
    reconnected?.()
    await vi.waitFor(() => expect(refresh).toHaveBeenCalledTimes(3))
    expect(signalr.connection.invoke).toHaveBeenCalledWith('SubscribeGroup', 'group-1')
    expect(signalr.connection.invoke).toHaveBeenCalledWith('SubscribeGame', 'group-1', 'game-1')

    await client.setGame('game-2')
    expect(signalr.connection.invoke).toHaveBeenCalledWith('UnsubscribeGame', 'group-1', 'game-1')
    expect(signalr.connection.invoke).toHaveBeenCalledWith('SubscribeGame', 'group-1', 'game-2')
    await client.stop()
    expect(signalr.connection.stop).toHaveBeenCalledOnce()
  })

  it('clears access when the server changes active group permissions', async () => {
    const onAccessRevoked = vi.fn()
    const session = { getAccessToken: vi.fn() } as unknown as AuthSession
    const { connectRealtime } = await import('./realtimeClient')
    await connectRealtime(
      session,
      'group-1',
      () => null,
      vi.fn().mockResolvedValue(undefined),
      onAccessRevoked,
      vi.fn(),
    )

    signalr.handlers.get('AccessChanged')?.({ groupId: 'other-group' } as never)
    expect(onAccessRevoked).not.toHaveBeenCalled()
    signalr.handlers.get('AccessChanged')?.({ groupId: 'group-1' } as never)
    await vi.waitFor(() => expect(onAccessRevoked).toHaveBeenCalledOnce())
    expect(signalr.connection.stop).toHaveBeenCalledOnce()
  })
})
