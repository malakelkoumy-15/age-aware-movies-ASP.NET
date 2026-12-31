import { useApp } from '../store'

export function AgeBadge({ label }) {
  return <span className={`badge ${label.replace(/\s/g, '')}`} title={`Age rating: ${label}`}>{label}</span>
}

export function Poster({ m, onClick }) {
  const { ratings } = useApp()
  const mine = ratings[m.id]
  return (
    <button className="poster" onClick={onClick} aria-label={`${m.title} (${m.year}), details`}>
      {m.poster
        ? <img src={m.poster} alt="" loading="lazy" />
        : <span className="noimg">{m.title}</span>}
      <AgeBadge label={m.age_label} />
      {mine && <span className="rated" aria-label={mine === 'like' ? 'You liked this' : 'You did not like this'}>
        {mine === 'like' ? '👍' : '👎'}</span>}
    </button>
  )
}

export function RateButtons({ m }) {
  const { ratings, rate } = useApp()
  const mine = ratings[m.id]
  return (
    <div className="rate">
      <button className={`like ${mine === 'like' ? 'on' : ''}`} aria-pressed={mine === 'like'}
              onClick={() => rate(m, 'like')} title="I like this film">👍<span className="sr-only">Like {m.title}</span></button>
      <button className={`dislike ${mine === 'dislike' ? 'on' : ''}`} aria-pressed={mine === 'dislike'}
              onClick={() => rate(m, 'dislike')} title="Not for me">👎<span className="sr-only">Dislike {m.title}</span></button>
    </div>
  )
}

export default function MovieCard({ m, showReason = true, rateable = true }) {
  const { openFilm } = useApp()
  return (
    <article className="card">
      <Poster m={m} onClick={() => openFilm(m.id)} />
      <div>
        <div className="title">{m.title}</div>
        <div className="meta" style={{ display: 'flex', gap: 10 }}>
          <span>{m.year}</span>{m.match != null && <span className="match">{m.match}% match</span>}
        </div>
        {showReason && m.reason && <div className="reason">{m.reason}</div>}
      </div>
      {rateable && <RateButtons m={m} />}
    </article>
  )
}

export function Row({ title, items, note }) {
  if (!items?.length) return null
  return (
    <section className="row">
      <h2>{title}</h2>
      {note && <p className="muted small" style={{ marginTop: -8, marginBottom: 12 }}>{note}</p>}
      <div className="scroller">{items.map(m => <MovieCard key={m.id} m={m} showReason={false} />)}</div>
    </section>
  )
}

export function Skeletons({ n = 6 }) {
  return <div className="grid">{Array.from({ length: n }, (_, i) => <div key={i} className="skel" />)}</div>
}
