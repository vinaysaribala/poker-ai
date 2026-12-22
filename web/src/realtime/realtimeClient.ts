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

  async function synchronizeSubscriptions() {
    const groupJoined = await connection.invoke<boolean>('SubscribeGroup', groupId)
    if (!groupJoined) {
      active = false
      await onAccessRevoked()
      throw new Error('Group subscription was denied.')
    }

    const gameId = getGameId()
    if (subscribedGameId && subscribedGameId !== gameId) {
      await connection.invoke('UnsubscribeGame', groupId, subscribedGameId)
      subscribedGameId = null
    }
    if (gameId && gameId !== subscribedGameId) {
      const gameJoined = await connection.invoke<boolean>('SubscribeGame', groupId, gameId)
      if (!gameJoined) throw new Error('Game subscription was denied.')
      subscribedGameId = gameId
    }
  }

  connection.on('GroupChanged', (change: RealtimeResourceChanged) => {
    if (change.groupId === groupId) queueRefresh()
  })
  connection.on('AccessChanged', (event: { groupId: string }) => {
    if (event.groupId !== groupId) return
    active = false
    void connection.stop().catch(onFailure)
    void Promise.resolve(onAccessRevoked()).catch(onFailure)
  })
  connection.onreconnected(() => {
    subscribedGameId = null
    void synchronizeSubscriptions()
      .then(queueRefresh)
      .catch(() => {
        if (active) onFailure()
      })
  })
  connection.onclose(() => {
    if (active) onFailure()
  })

  try {
    await connection.start()
    await synchronizeSubscriptions()
    queueRefresh()
  } catch (error) {
    active = false
    await connection.stop()
    throw error
  }

  return {
    setGame: async gameId => {
      if (!active || connection.state !== HubConnectionState.Connected) return
      if (subscribedGameId && subscribedGameId !== gameId) {
        await connection.invoke('UnsubscribeGame', groupId, subscribedGameId)
        subscribedGameId = null
      }
      if (gameId && gameId !== subscribedGameId) {
        const gameJoined = await connection.invoke<boolean>('SubscribeGame', groupId, gameId)
        if (!gameJoined) throw new Error('Game subscription was denied.')
        subscribedGameId = gameId
      }
    },
    stop: async () => {
      active = false
      await connection.stop()
    },
  }
}
