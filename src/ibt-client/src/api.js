// All calls from the screens to the ASP.NET API go through here.
// The address, the login token and its renewal are handled in lib/api.ts.
import { api as http } from './lib/api'

export class ApiError extends Error {
  constructor(message, status) { super(message); this.status = status }
}

let onUnauthorized = () => {}
export function handleUnauthorized(fn) { onUnauthorized = fn }

export async function api(path, { method = 'GET', body, timeout = 60000 } = {}) {
  let data
  try {
    // Screens write '/api/me'; lib/api.ts already adds the '/api' part.
    const res = await http.request({ url: path.replace(/^\/api/, ''), method, data: body, timeout })
    data = res.data
  } catch (e) {
    const status = e.response?.status ?? 0
    if (!status) throw new ApiError('The server cannot be reached. Check that the API is running, then try again.', 0)
    const errors = Object.values(e.response.data?.errors ?? {}).flat()
    const msg = errors.length ? errors.join(' ') : e.response.data?.message
    if (status === 401) onUnauthorized(msg)
    throw new ApiError(msg || `Something went wrong (error ${status}). Try again.`, status)
  }
  // Writes answer { success, data, message }. Screens only want the data, or an error.
  if (data && typeof data === 'object' && typeof data.success === 'boolean') {
    if (!data.success) throw new ApiError(data.message || 'Something went wrong. Try again.', 400)
    return data.data ?? data
  }
  return data
}

export const rate = (id, action) =>
  action ? api(`/api/ratings/${id}`, { method: 'PUT', body: { action } }) : api(`/api/ratings/${id}`, { method: 'DELETE' })
