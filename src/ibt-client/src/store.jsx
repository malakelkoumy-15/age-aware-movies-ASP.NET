import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState } from 'react'
import { api, handleUnauthorized, rate as rateApi } from './api'
import { clearTokens, isLoggedIn } from './lib/api'

const Ctx = createContext(null)
export const useApp = () => useContext(Ctx)

// Shared state: who is logged in, ratings (so every poster shows the same 👍/👎),
// the open film window, and short messages (toasts).
export function AppProvider({ children }) {
  const [user, setUser] = useState(null)
  const [ready, setReady] = useState(false)
  const [ratings, setRatings] = useState({})          // movie id -> 'like' | 'dislike'
  const [version, setVersion] = useState(0)            // goes up after every rating, so lists reload
  const [openId, setOpenId] = useState(null)           // the film shown in the film window
  const [toast, setToast] = useState(null)
  const toastTimer = useRef()

  const say = useCallback((text, err = false) => {
    clearTimeout(toastTimer.current)
    setToast({ text, err })
    toastTimer.current = setTimeout(() => setToast(null), err ? 6000 : 2600)
  }, [])

  // Forget the login in this browser, without asking the server.
  const endSession = useCallback((msg) => {
    clearTokens(); setUser(null); setRatings({}); setOpenId(null)
    if (msg) say(msg, true)
  }, [say])

  // Log out: the server also cancels the token that renews the login.
  const logout = useCallback(async () => {
    try { await api('/api/auth/logout', { method: 'POST' }) } catch { /* log out here anyway */ }
    endSession()
  }, [endSession])

  useEffect(() => { handleUnauthorized(msg => endSession(msg || 'Log in again to continue.')) }, [endSession])

  const loadRatings = useCallback(async () => {
    const list = await api('/api/ratings')
    setRatings(Object.fromEntries(list.map(m => [m.id, m.my_rating])))
  }, [])

  // On start: if a login is saved, check it and load the account.
  useEffect(() => {
    if (!isLoggedIn()) { setReady(true); return }
    api('/api/me').then(u => { setUser(u); return loadRatings() })
      .catch(e => {
        if (e.status === 404) endSession('This account no longer exists.')
        else if (e.status !== 401) say(e.message, true)
      })
      .finally(() => setReady(true))
  }, [endSession, loadRatings, say])

  const refreshUser = useCallback(async () => setUser(await api('/api/me')), [])

  // Like / dislike. Clicking the active choice again removes the rating.
  const rate = useCallback(async (movie, action) => {
    const before = ratings[movie.id] || null
    const next = before === action ? null : action
    setRatings(r => ({ ...r, [movie.id]: next }))
    try {
      await rateApi(movie.id, next)
      setUser(u => u && {
        ...u,
        n_likes: u.n_likes + (next === 'like') - (before === 'like'),
        n_dislikes: u.n_dislikes + (next === 'dislike') - (before === 'dislike'),
      })
      setVersion(v => v + 1)
    } catch (e) {
      setRatings(r => ({ ...r, [movie.id]: before }))
      say(e.message, true)
    }
  }, [ratings, say])

  const value = useMemo(() => ({
    user, ready, ratings, version, logout, endSession, refreshUser, rate, say, loadRatings, setVersion,
    openFilm: setOpenId, openId,
  }), [user, ready, ratings, version, logout, endSession, refreshUser, rate, say, loadRatings, openId])

  return (
    <Ctx.Provider value={value}>
      {children}
      {toast && <div className={`toast ${toast.err ? 'err' : ''}`} role="status">{toast.text}</div>}
    </Ctx.Provider>
  )
}
