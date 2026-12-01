import { apiClient } from '../apiClient'
import type { Receiving, ReceivingLineInput } from '../../types/purchasing'

function receivingPath(receivingId: string, action = ''): string {
  return `/receivings/${encodeURIComponent(receivingId)}${action}`
}

export async function getReceiving(receivingId: string): Promise<Receiving> {
  const { data } = await apiClient.get<Receiving>(receivingPath(receivingId))
  return data
}

/** Creates a DRAFT receiving. Zero-quantity allocations are not stored by the Backend. */
export async function createReceiving(purchaseId: string, lines: ReceivingLineInput[]): Promise<Receiving> {
  const { data } = await apiClient.post<Receiving>(
    `/purchases/${encodeURIComponent(purchaseId)}/receiving`,
    { lines },
  )
  return data
}

export async function updateReceiving(receivingId: string, lines: ReceivingLineInput[]): Promise<Receiving> {
  const { data } = await apiClient.put<Receiving>(receivingPath(receivingId), { lines })
  return data
}

/** Cancels a DRAFT receiving; the purchase stays DRAFT. */
export async function cancelDraftReceiving(receivingId: string): Promise<Receiving> {
  const { data } = await apiClient.post<Receiving>(receivingPath(receivingId, '/cancel-draft'))
  return data
}

/** Cancels a zero-quantity receiving and its purchase (policy ConfirmReceiving). */
export async function cancelZeroReceipt(receivingId: string): Promise<Receiving> {
  const { data } = await apiClient.post<Receiving>(receivingPath(receivingId, '/cancel-zero-receipt'))
  return data
}

/** Confirms the receiving; the Backend updates inventory in one transaction (policy ConfirmReceiving). */
export async function confirmReceiving(receivingId: string): Promise<Receiving> {
  const { data } = await apiClient.post<Receiving>(receivingPath(receivingId, '/confirm'))
  return data
}
