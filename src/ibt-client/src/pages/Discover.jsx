import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { useApp } from '../store'
import MovieCard, { Skeletons } from '../components/MovieCard'

// Under 13: a varied poster grid with big 👍/👎 buttons.
// 13 and over: search for films you know, or rate popular films.
export default function Discover() {
  const { user, say } = useApp()
  const kids = user.uses_grid
  const [page, setPage] = useState(0)
  const [grid, setGrid] = useState(null)
  const [q, setQ] = useState('')
  const [hits, setHits] = useState(null)

  useEffect(() => {
    let live = true
    setGrid(null)
    api(`/api/grid?page=${page}`).then(g => live && setGrid(g)).catch(e => say(e.message, true))
    return () => { live = false }
  }, [page, say])

  useEffect(() => {
    if (q.trim().length < 2) { setHits(null); return }
    const t = setTimeout(() => api(`/api/movies/search?q=${encodeURIComponent(q.trim())}`).then(setHits).catch(e => say(e.message, true)), 250)
    return () => clearTimeout(t)
  }, [q, say])

  const rated = user.n_likes + user.n_dislikes
  return (
    <div className="wrap page">
      <div className="page-head">
        <div>
          <h1>{kids ? 'Which films do you like?' : 'Tell us what you like'}</h1>
          <p>{kids
            ? 'Tap 👍 for films you like and 👎 for films you don’t. Your list in For you changes after every tap.'
            : 'Search for films you have seen, or rate the popular ones below. Your list in For you changes after every rating.'}</p>
        </div>
        <div style={{ display: 'flex', gap: 10, alignItems: 'center' }}>
          <span className="muted">{user.n_likes} liked, {user.n_dislikes} not liked</span>
          {rated > 0 && <Link to="/" className="btn primary">See my films</Link>}
        </div>
      </div>

      {!kids && (
        <div style={{ marginBottom: 32 }}>
          <label className="search">
            <span aria-hidden="true">🔎</span>
            <span className="sr-only">Search for a film</span>
            <input value={q} onChange={e => setQ(e.target.value)} placeholder="Search for a film, for example Matrix" />
            {q && <button className="btn small" onClick={() => setQ('')}>Clear</button>}
          </label>
          {hits && (
            <section style={{ marginTop: 22 }}>
              <h2 style={{ marginBottom: 14 }}>{hits.length ? `Results for “${q.trim()}”` : `No suitable films match “${q.trim()}”`}</h2>
              <div className="grid">{hits.map(m => <MovieCard key={m.id} m={m} />)}</div>
            </section>
          )}
        </div>
      )}

      {(!hits || kids) && <>
        {!kids && <h2 style={{ marginBottom: 14 }}>Popular films to rate</h2>}
        {!grid ? <Skeletons n={12} /> :
          <div className={`grid ${kids ? 'kids big' : ''}`}>{grid.items.map(m => <MovieCard key={m.id} m={m} showReason={false} />)}</div>}
        <div style={{ display: 'flex', gap: 12, alignItems: 'center', marginTop: 28 }}>
          <button className="btn" onClick={() => { setPage(p => p + 1); window.scrollTo({ top: 0 }) }}>Show other films</button>
          {grid && <span className="muted small">Page {grid.page + 1} of {grid.pages}</span>}
        </div>
      </>}
    </div>
  )
}
