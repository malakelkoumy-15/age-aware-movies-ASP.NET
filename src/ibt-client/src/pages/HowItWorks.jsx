import { useEffect, useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { api } from '../api'
import { useApp } from '../store'

function Compare() {
  const { say } = useApp()
  const [params, setParams] = useSearchParams()
  const [q, setQ] = useState('')
  const [hits, setHits] = useState([])
  const [res, setRes] = useState(null)
  const id = params.get('compare')

  useEffect(() => {
    if (q.trim().length < 2) { setHits([]); return }
    const t = setTimeout(() => api(`/api/movies/search?q=${encodeURIComponent(q.trim())}`).then(h => setHits(h.slice(0, 8))).catch(() => {}), 250)
    return () => clearTimeout(t)
  }, [q])

  useEffect(() => {
    if (!id) return
    setRes(null)
    api(`/api/compare?movie_id=${id}`).then(setRes).catch(e => say(e.message, true))
  }, [id, say])

  const base = new Set((res?.current || []).map(m => m.id))
  const col = (title, list, compareTo) => (
    <div className="panel">
      <h3>{title}</h3>
      <ol>{list.map(m => <li key={m.id} className={compareTo && !compareTo.has(m.id) ? 'changed' : ''}>{m.title}</li>)}</ol>
    </div>
  )
  return (
    <section id="compare" style={{ marginTop: 48 }}>
      <h2>Like vs dislike: what changes?</h2>
      <p className="muted" style={{ margin: '8px 0 16px', maxWidth: '64ch' }}>
        Pick a film. The recommender runs three times on your ratings: unchanged, with a 👍 for the film, and with a 👎.
        Films that are new compared with your current list are highlighted.
      </p>
      <label className="search">
        <span aria-hidden="true">🔎</span><span className="sr-only">Choose a film</span>
        <input value={q} onChange={e => setQ(e.target.value)} placeholder="Choose a film, for example Toy Story" />
      </label>
      {hits.length > 0 && (
        <div className="chips" style={{ marginTop: 12 }}>
          {hits.map(m => <button key={m.id} className="chip" onClick={() => { setParams({ compare: m.id }); setQ(''); }}>{m.title} ({m.year})</button>)}
        </div>
      )}
      {id && !res && <p className="muted" style={{ marginTop: 16 }}>Running the recommender three times…</p>}
      {res && <>
        <p style={{ margin: '18px 0 12px' }}>Film: <b>{res.film.title}</b> ({res.film.year})</p>
        <div className="three">
          {col('Your current list', res.current)}
          {col('👍 If you like it', res.if_like, base)}
          {col('👎 If you dislike it', res.if_dislike, base)}
        </div>
      </>}
    </section>
  )
}

export default function HowItWorks() {
  const { version, say } = useApp()
  const [about, setAbout] = useState(null)
  const [trace, setTrace] = useState(null)
  const [tests, setTests] = useState(null)
  const [running, setRunning] = useState(false)
  const runTests = () => {
    setRunning(true)
    api('/api/tests', { timeout: 180000 }).then(setTests).catch(e => say(e.message, true)).finally(() => setRunning(false))
  }
  const [scores, setScores] = useState([])

  useEffect(() => { api('/api/about').then(setAbout).catch(e => say(e.message, true)) }, [say])
  useEffect(() => {
    api('/api/recommendations').then(d => { setTrace(d.trace); setScores(d.personal ? d.items : []) }).catch(() => {})
  }, [version])
  useEffect(() => {
    if (window.location.hash === '#compare') setTimeout(() => document.getElementById('compare')?.scrollIntoView(), 300)
  }, [])

  return (
    <div className="wrap page">
      <div className="page-head">
        <div>
          <h1>How it works</h1>
          <p>This is not a list of fixed rules. A trained model gives every film a score from your own ratings, and an age rule decides which films may be shown.</p>
        </div>
      </div>

      {about && (
        <section className="two">
          <div className="panel">
            <h2 style={{ marginBottom: 14 }}>From your ratings to your list</h2>
            <ol className="steps">
              <li><span><b>Your ratings are read</b> from the database: every 👍 and 👎, in time order.</span></li>
              <li><span><b>A taste profile is built.</b> A 👍 adds a film’s genres, title words and decade (weight +{about.like});
                a 👎 subtracts them at half strength ({about.dislike}). Each older rating counts ×{about.recency}.</span></li>
              <li><span><b>Every one of the {about.films.toLocaleString()} films gets a score:</b> {about.w_cf} × collaborative (RP3β) + {about.w_content} × content.</span></li>
              <li><span><b>Two small adjustments.</b> Posters you saw but did not choose lose {about.seen_penalty}. Under age {about.young_age},
                films that are not children’s or animated films lose {about.young_penalty}.</span></li>
              <li><span><b>The age rule</b> walks down the ranking and skips every film above your age tier. The first 10 that pass are your list.</span></li>
            </ol>
          </div>
          <div className="panel" style={{ display: 'grid', gap: 14, alignContent: 'start' }}>
            <h2>The two parts of the score</h2>
            <p><b>Collaborative (RP3β).</b> Learned from about one million real ratings (MovieLens-1M). From a film you liked, it walks
              to the people who liked it and on to the other films they liked. Very popular films are scaled down
              (α = {about.alpha}, β = {about.beta}, {about.neighbours} neighbours per film).</p>
            <p><b>Content.</b> Compares what films are: genres, title words and decade. Rare features, such as “Babe” in a title,
              count more than common ones, such as Drama. This is how sequels are found.</p>
            <p><b>Girl or boy</b> is only used for the very first suggestions, before anything is rated. It never changes which films are allowed.</p>
            <p className="muted small">The film catalogue is MovieLens-1M, which ends in 2000, so newer films (for example Toy Story 3) are not included.</p>
          </div>
        </section>
      )}

      {trace && (
        <section style={{ marginTop: 48 }}>
          <h2 style={{ marginBottom: 14 }}>What happened in the backend for your list</h2>
          <div className="panel" style={{ padding: 0, overflowX: 'auto' }}>
            <table><tbody>{trace.map(t => <tr key={t.step}><th style={{ width: '32%' }}>{t.step}</th><td>{t.value}</td></tr>)}</tbody></table>
          </div>
          {scores.length > 0 && (
            <div className="panel" style={{ padding: 0, overflowX: 'auto', marginTop: 16 }}>
              <table>
                <thead><tr><th>Your film</th><th>Collaborative (RP3β)</th><th>Content</th><th>Final score</th><th>Reason</th></tr></thead>
                <tbody>{scores.map(m => <tr key={m.id}><td>{m.title}</td><td>{m.scores.collaborative}</td><td>{m.scores.content}</td>
                  <td><b>{m.scores.final}</b></td><td className="muted">{m.reason}</td></tr>)}</tbody>
              </table>
            </div>
          )}
        </section>
      )}

      <Compare />

      <section style={{ marginTop: 48 }}>
        <div className="page-head" style={{ marginBottom: 14 }}>
          <h2>Automated test cases</h2>
          {!tests && <button className="btn" disabled={running} onClick={runTests}>{running ? 'Running the tests… (up to a minute)' : 'Run the 17 test cases'}</button>}
          {tests && <span className={tests.passed === tests.total ? 'pass' : 'fail'}>{tests.passed} of {tests.total} passed</span>}
        </div>
        <p className="muted" style={{ maxWidth: '64ch' }}>Each test runs the real recommender on MovieLens-1M and checks one behaviour, for example that
          Toy Story 2 comes first after liking Toy Story, or that no film above the age tier is ever shown.</p>
        {tests && (
          <div className="panel" style={{ padding: 0, overflowX: 'auto', marginTop: 16 }}>
            <table>
              <thead><tr><th>Test</th><th>Input</th><th>Expected</th><th>Actual</th><th>Result</th></tr></thead>
              <tbody>{tests.cases.map(t => (
                <tr key={t.ID}><td><b>{t.ID}</b> {t['Test case']}</td><td>{t.Input}</td><td>{t.Expected}</td>
                  <td className="muted">{t.Actual}</td><td className={t.Result === 'PASS' ? 'pass' : 'fail'}>{t.Result}</td></tr>
              ))}</tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  )
}
