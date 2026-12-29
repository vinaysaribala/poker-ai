import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr'
import type { AuthSession } from '../auth/authClient'

export type RealtimeResourceChanged = {
  eventId: string
  groupId: string
  resourceType: string
  resourceId: string | null
  groupVersion: number
  resourceVersion: number
}

export type RealtimeConnection = {
  setGame: (gameId: string | null) => Promise<void>
  stop: () => Promise<void>
}

export async function connectRealtime(
  session: AuthSession,
  groupId: string,
  getGameId: () => string | null,
  onRefresh: () => Promise<void>,
  onAccessRevoked: () => void | Promise<void>,
  onFailure: () => void,
): Promise<RealtimeConnection> {
  const connection = new HubConnectionBuilder()
    .withUrl('/hubs/realtime', {
      accessTokenFactory: () => session.getAccessToken(),
    })
    .withAutomaticReconnect()
    .configureLogging(LogLevel.Error)
    .build()

  let active = true
  let subscribedGameId: string | null = null
  let refreshQueue = Promise.resolve()

  function queueRefresh() {
    refreshQueue = refreshQueue
      .then(async () => {
        if (active) await onRefresh()
      })
      .catch(() => {
        if (active) onFailure()
      })
  }

  async function clearAccess() {
    if (!active) return
    active = false
    await onAccessRevoked()
  }

  async function subscribeGame(gameId: string) {
    const joined = await connection.invoke<boolean>('SubscribeGame', groupId, gameId)
    if (!active) return
    if (!joined) {
      if (getGameId() !== gameId) return
      await clearAccess()
      throw new Error('Game subscription was denied.')
    }
    subscribedGameId = gameId
  }

  async function synchronizeSubscriptions() {
    if (!active) return
    const groupJoined = await connection.invoke<boolean>('SubscribeGroup', groupId)
    if (!active) return
    if (!groupJoined) {
      await clearAccess()
      throw new Error('Group subscription was denied.')
    }

    const gameId = getGameId()
    if (subscribedGameId && subscribedGameId !== gameId) {
      await connection.invoke('UnsubscribeGame', groupId, subscribedGameId)
      subscribedGameId = null
    }
    if (gameId && gameId !== subscribedGameId) await subscribeGame(gameId)
  }

  connection.on('GroupChanged', (change: RealtimeResourceChanged) => {
    if (change.groupId === groupId) queueRefresh()
  })
  connection.on('AccessChanged', (event: { groupId: string }) => {
    if (event.groupId !== groupId) return
    if (!active) return
    void connection.stop().catch(onFailure)
    void clearAccess().catch(onFailure)
  })
  connection.onreconnecting(() => {
    if (!active) return
    void clearAccess().catch(onFailure)
    void connection.stop().catch(onFailure)
  })
  connection.onreconnected(() => {
    if (!active) return
    subscribedGameId = null
    void synchronizeSubscriptions()
      .then(queueRefresh)
      .catch(async () => {
        if (active) {
          onFailure()
          await clearAccess().catch(onFailure)
        }
        await connection.stop().catch(onFailure)
      })
  })
  connection.onclose(() => {
    if (active) void clearAccess().catch(onFailure)
  })

  try {
    await connection.start()
    await synchronizeSubscriptions()
    queueRefresh()
  } catch (error) {
    try {
      await clearAccess()
    } finally {
      await connection.stop()
    }
    throw error
  }

  return {
    setGame: async gameId => {
      if (!active || connection.state !== HubConnectionState.Connected) return
      if (subscribedGameId && subscribedGameId !== gameId) {
        await connection.invoke('UnsubscribeGame', groupId, subscribedGameId)
        subscribedGameId = null
      }
      if (gameId && gameId !== subscribedGameId) await subscribeGame(gameId)
    },
    stop: async () => {
      active = false
      await connection.stop()
    },
  }
}
