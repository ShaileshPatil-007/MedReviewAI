import type {
    LineOfBusiness,
    ReviewCase,
    ReviewerDecision,
    ReviewerOutcome,
    ReviewUrgency,
    UploadTicket,
} from '../types'

export const maxUploadBytes = 20 * 1024 * 1024

interface ProblemDetails {
    title?: string
    errors?: Record<string, string[]>
}

async function readError(response: Response): Promise<string> {
    if (response.status === 429) {
        return 'Too many uploads. Wait a minute and try again.'
    }

    try {
        const problem = (await response.json()) as ProblemDetails
        const details = Object.values(problem.errors ?? {}).flat()
        return details.length > 0 ? details.join(' ') : (problem.title ?? `Request failed (${response.status}).`)
    } catch {
        return `Request failed (${response.status}).`
    }
}

export async function requestUploadTicket(
    file: File,
    lineOfBusiness: LineOfBusiness,
    urgency: ReviewUrgency,
): Promise<UploadTicket> {
    const response = await fetch('/api/requests/upload-ticket', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ fileName: file.name, sizeBytes: file.size, lineOfBusiness, urgency }),
    })

    if (!response.ok) {
        throw new Error(await readError(response))
    }

    return (await response.json()) as UploadTicket
}

/**
 * Sends the file straight to Blob Storage. The gateway never touches the bytes.
 * XMLHttpRequest is used because fetch cannot report upload progress.
 */
export function uploadToBlob(
    ticket: UploadTicket,
    file: File,
    onProgress: (percent: number) => void,
): Promise<void> {
    return new Promise((resolve, reject) => {
        const request = new XMLHttpRequest()
        request.open('PUT', ticket.uploadUrl)
        request.setRequestHeader('x-ms-blob-type', 'BlockBlob')
        request.setRequestHeader('Content-Type', 'application/pdf')

        request.upload.onprogress = (event) => {
            if (event.lengthComputable) {
                onProgress(Math.round((event.loaded / event.total) * 100))
            }
        }

        request.onload = () => {
            if (request.status === 201) {
                resolve()
            } else {
                reject(new Error(`Blob Storage refused the upload (${request.status}).`))
            }
        }

        request.onerror = () =>
            reject(new Error('The upload could not reach Blob Storage. Check the CORS rule and your network.'))

        request.send(file)
    })
}

/** Returns null while the agents are still working. */
export async function fetchCase(requestId: string): Promise<ReviewCase | null> {
    const response = await fetch(`/api/requests/${requestId}`)

    if (response.status === 404) {
        return null
    }

    if (!response.ok) {
        throw new Error(await readError(response))
    }

    return (await response.json()) as ReviewCase
}

export async function submitDecision(
    requestId: string,
    outcome: ReviewerOutcome,
    reviewerName: string,
    reason: string,
): Promise<ReviewerDecision> {
    const response = await fetch(`/api/requests/${requestId}/decision`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ outcome, reviewerName, reason }),
    })

    if (response.status === 404) {
        throw new Error('There is no saved recommendation for this request yet.')
    }

    if (response.status === 409) {
        throw new Error('Another reviewer already decided this request. Reload the page to see the decision.')
    }

    if (!response.ok) {
        throw new Error(await readError(response))
    }

    return (await response.json()) as ReviewerDecision
}

/** Development only: plays a scripted request through the Service Bus topic. */
export async function simulateWorkflow(requestId: string): Promise<void> {
    const response = await fetch(`/dev/requests/${requestId}/simulate`, { method: 'POST' })

    if (!response.ok) {
        throw new Error(await readError(response))
    }
}