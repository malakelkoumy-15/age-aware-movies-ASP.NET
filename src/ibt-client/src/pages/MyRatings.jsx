import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { useApp } from '../store'
import MovieCard from '../components/MovieCard'

function TasteBars({ items }) {
  const max = Math.max(...items.map(t => Math.abs(t.weight)), 1e-9)
  return (
    <div className="bars">
      {items.map(t => (
        <div className="bar" key={t.feature}>
          <span>{t.feature}</span>
          <div className="track">
            <div className={`fill ${t.weight < 0 ? 'neg' : ''}`} style={{ left: 0, width: `${(Math.abs(t.weight) / max) * 100}%` }} />
          </div>
          <b style={{ color: t.weight < 0 ? 'var(--dislike)' : 'var(--g)' }}>{t.weight > 0 ? '+' : ''}{t.weight.toFixed(2)}</b>
        </div>
      ))}
    </div>
  )
}

export default function MyRatings() {
  const { version, say, setVersion, loadRatings, refreshUser } = useApp()
  const [list, setList] = useState(null)
  const [taste, setTaste] = useState([])

  useEffect(() => {
    api('/api/ratings').then(setList).catch(e => say(e.message, true))
    // Asked separately, so the list still shows when the recommender is not running.
    api('/api/taste').then(setTaste).catch(e => { setTaste([]); say(e.message, true) })
  }, [version, say])

  async function clearAll() {
    if (!window.confirm('Remove all your ratings? Your recommendations start again from the beginning.')) return
    try {
      await api('/api/ratings', { method: 'DELETE' })
      await Promise.all([loadRatings(), refreshUser()]); setVersion(v => v + 1); say('All ratings removed')
    } catch (e) { say(e.message, true) }
  }

  if (!list) return <div className="wrap page muted">Loading…</div>
  const likes = list.filter(m => m.my_rating === 'like'), dislikes = list.filter(m => m.my_rating === 'dislike')
  return (
    <div className="wrap page">
      <div className="page-head">
        <div>
          <h1>My ratings</h1>
          <p>Everything you rated, newest first. Newer ratings count more: each older one weighs a little less.</p>
        </div>
        {list.length > 0 && <button className="btn danger" onClick={clearAll}>Remove all ratings</button>}
      </div>

      {list.length === 0 ? (
        <div className="empty panel">
          <h2>Nothing rated yet</h2>
          <p>Rate a few films and the recommender starts learning your taste.</p>
          <Link className="btn primary" to="/discover">Rate films</Link>
        </div>
      ) : <>
        {taste.length > 0 && <section className="panel" style={{ marginBottom: 36 }}>
          <h2 style={{ marginBottom: 6 }}>What the recommender learned about you</h2>
          <p className="muted small" style={{ marginBottom: 18 }}>Green features pull similar films up. Red ones come from films you did not like and push similar films down.</p>
          <TasteBars items={taste} />
        </section>}
        {likes.length > 0 && <section style={{ marginBottom: 36 }}>
          <h2 style={{ marginBottom: 14 }}>Films you like ({likes.length})</h2>
          <div className="grid">{likes.map(m => <MovieCard key={m.id} m={{ ...m, reason: `Weight now ${m.weight}` }} />)}</div>
        </section>}
        {dislikes.length > 0 && <section>
          <h2 style={{ marginBottom: 14 }}>Films you did not like ({dislikes.length})</h2>
          <div className="grid">{dislikes.map(m => <MovieCard key={m.id} m={{ ...m, reason: `Weight now ${m.weight}` }} />)}</div>
        </section>}
      </>}
    </div>
  )
}
