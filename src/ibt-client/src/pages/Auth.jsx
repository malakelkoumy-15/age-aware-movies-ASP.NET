import { useEffect, useState } from 'react'
import { api } from '../api'
import { Logo } from '../components/Layout'

function Field({ label, hint, ...props }) {
  return (
    <div className="field">
      <label htmlFor={props.id}>{label}</label>
      <input {...props} />
      {hint && <span className="hint">{hint}</span>}
    </div>
  )
}

export default function Auth() {
  const [mode, setMode] = useState('login')
  const [f, setF] = useState({ email: '', name: '', age: '', gender: null })
  const [err, setErr] = useState('')
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState('')
  const [wall, setWall] = useState([])
  const set = k => e => setF({ ...f, [k]: e.target.value })

  useEffect(() => { api('/api/showcase').then(setWall).catch(() => {}) }, [])

  async function submit(e) {
    e.preventDefault(); setErr(''); setDone('')
    const email = f.email.trim()
    if (!email) return setErr('Enter your email address.')
    if (mode === 'signup') {
      const age = Number(f.age)
      if (!Number.isInteger(age) || age < 3 || age > 99) return setErr('Enter an age between 3 and 99. It decides which films can be shown.')
    }
    setBusy(true)
    try {
      if (mode === 'signup') {
        await api('/api/auth/register', { method: 'POST', body: {
          email, displayName: f.name, age: Number(f.age), gender: Number(f.age) < 18 ? f.gender : null } })
      }
      await api('/api/auth/send-magic-link', { method: 'POST', body: { email } })
      // The same message whether the account exists or not, so nobody can find out who has one.
      setDone(`If there is an account for ${email}, its login link is ready. It works once, for 15 minutes.`)
    } catch (e) { setErr(e.message) } finally { setBusy(false) }
  }

  const tiles = Array.from({ length: 24 }, (_, i) => wall[i % Math.max(wall.length, 1)])
  return (
    <div className="auth">
      <div className="wall" aria-hidden={false}>
        <div className="tiles" aria-hidden="true">
          {tiles.map((src, i) => <div key={i} style={src ? { backgroundImage: `url(${src})` } : undefined} />)}
        </div>
        <div className="over">
          <div className="brand"><Logo /> Age-Aware Movies</div>
          <h1>Films they’ll love, at the right age.</h1>
          <p>Rate a few posters and the recommender learns your taste. An age rule then makes sure only suitable films are shown.</p>
          <div className="tiers">
            <span className="badge G">Under 7: G</span><span className="badge PG">7–12: up to PG</span>
            <span className="badge PG-13">13–17: up to PG-13</span><span className="badge R">18+: all films</span>
          </div>
        </div>
      </div>

      <div className="form-side">
        <form onSubmit={submit} noValidate>
          <div className="tabs" role="tablist">
            <button type="button" role="tab" aria-selected={mode === 'login'} className={mode === 'login' ? 'on' : ''}
                    onClick={() => { setMode('login'); setErr(''); setDone('') }}>Log in</button>
            <button type="button" role="tab" aria-selected={mode === 'signup'} className={mode === 'signup' ? 'on' : ''}
                    onClick={() => { setMode('signup'); setErr(''); setDone('') }}>Create account</button>
          </div>
          <h2>{mode === 'login' ? 'Welcome back' : 'Create an account'}</h2>
          <Field id="email" label="Email" type="email" autoComplete="email" value={f.email} onChange={set('email')} required
                 hint={mode === 'signup' ? 'Every viewer needs a different address. There is no password.' : 'You get a link to log in. There is no password.'} />
          {mode === 'signup' && <>
            <Field id="name" label="Name" autoComplete="nickname" value={f.name} onChange={set('name')}
                   hint="3–40 letters, numbers, dots, dashes or underscores" />
            <Field id="age" label="Age of the viewer" type="number" inputMode="numeric" min="3" max="99" value={f.age} onChange={set('age')}
                   hint="Decides which films can be shown. You can change it later." />
            {f.age !== '' && Number(f.age) < 18 && (
              <div className="field">
                <span style={{ fontWeight: 600, fontSize: '.92rem' }}>Girl or boy? (optional)</span>
                <div className="seg" role="radiogroup">
                  {[[null, 'Prefer not to say'], ['F', 'Girl'], ['M', 'Boy']].map(([v, l]) => (
                    <button type="button" key={l} role="radio" aria-checked={f.gender === v} className={f.gender === v ? 'on' : ''}
                            onClick={() => setF({ ...f, gender: v })}>{l}</button>
                  ))}
                </div>
                <span className="hint">Only used for the very first suggestions, before anything is rated.</span>
              </div>
            )}
            <p className="muted small">We store the email address, the name, the age, the optional answer
              above and the films you rate. For a child, a parent should create the account.</p>
          </>}
          {err && <div className="error-banner" role="alert">{err}</div>}
          {done && <div className="note" role="status">{done}
            {import.meta.env.DEV && <> While developing, open it from the <b>API terminal</b>.</>}</div>}
          <button className="btn primary" disabled={busy} style={{ justifyContent: 'center', padding: '13px' }}>
            {busy ? 'One moment…' : mode === 'login' ? 'Send login link' : 'Create account'}
          </button>
        </form>
      </div>
    </div>
  )
}
