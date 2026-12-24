import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { useEffect, useState } from 'react'
import type { WorkflowEvent } from '../types'

export type StreamStatus = 'idle' | 'connecting' | 'live' | 'reconnecting' | 'disconnected'

interface StreamState {
    requestId: string | null
    status: StreamStatus
    events: WorkflowEvent[]
}

const emptyState: StreamState = { requestId: null, status: 'idle', events: [] }

/** Adds events, drops duplicates by ID, and keeps the timeline in time order. */
function mergeEvents(current: WorkflowEvent[], incoming: WorkflowEvent[]): WorkflowEvent[] {
    const byId = new Map(current.map((event) => [event.eventId, event]))
    for (const event of incoming) {
        byId.set(event.eventId, event)
    }
    return [...byId.values()].sort((a, b) => Date.parse(a.occurredAt) - Date.parse(b.occurredAt))
}

export function useRequestStream(requestId: string | null): StreamState {
    const [state, setState] = useState<StreamState>(emptyState)

    useEffect(() => {
        if (requestId === null) {
            return
        }

        let disposed = false

        // Ignore anything that arrives after this effect was cleaned up.
        const update = (change: (current: StreamState) => Partial<StreamState>) => {
            if (!disposed) {
                setState((previous) => {
                    const current = previous.requestId === requestId ? previous : { ...emptyState, requestId }
                    return { ...current, ...change(current) }
                })
            }
        }

        const connection = new HubConnectionBuilder()
            .withUrl('/hubs/reviews')
            .withAutomaticReconnect()
            .configureLogging(LogLevel.Warning)
            .build()

        const join = async () => {
            const history = await connection.invoke<WorkflowEvent[]>('JoinRequest', requestId)
            update((current) => ({ status: 'live', events: mergeEvents(current.events, history) }))
        }

        connection.on('WorkflowEventReceived', (event: WorkflowEvent) => {
            update((current) => ({ events: mergeEvents(current.events, [event]) }))
        })
        connection.onreconnecting(() => update(() => ({ status: 'reconnecting' })))
        // A reconnect gets a new connection ID, and group membership does not carry over.
        connection.onreconnected(() => {
            join().catch(() => update(() => ({ status: 'disconnected' })))
        })
        connection.onclose(() => update(() => ({ status: 'disconnected' })))

        const started = (async () => {
            update(() => ({ status: 'connecting' }))
            try {
                await connection.start()
                await join()
            } catch {
                update(() => ({ status: 'disconnected' }))
            }
        })()

        return () => {
            disposed = true
            // Wait for start() to settle: stopping a connection that is still starting logs an error.
            void started.then(() => {
                if (connection.state !== HubConnectionState.Disconnected) {
                    return connection.stop()
                }
            })
        }
    }, [requestId])

    // Right after requestId changes, do not show the previous request's timeline for one frame.
    return state.requestId === requestId ? state : { ...emptyState, requestId }
}