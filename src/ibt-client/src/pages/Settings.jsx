import { useState } from 'react'
import { api } from '../api'
import { useApp } from '../store'

export default function Settings() {
  const { user, refreshUser, setVersion, say, logout, endSession } = useApp()
  const [age, setAge] = useState(String(user.age))
  const [gender, setGender] = useState(user.gender)
  const [confirm, setConfirm] = useState('')
  const [busy, setBusy] = useState(false)

  async function save(e) {
    e.preventDefault()
    const a = Number(age)
    if (!Number.isInteger(a) || a < 3 || a > 99) return say('Enter an age between 3 and 99.', true)
    setBusy(true)
    try {
      await api('/api/me', { method: 'PATCH', body: { age: a, gender: gender || '' } })
      await refreshUser(); setVersion(v => v + 1); say('Settings saved')
    } catch (e) { say(e.message, true) } finally { setBusy(false) }
  }

  async function remove() {
    setBusy(true)
    try { await api('/api/me', { method: 'DELETE' }); endSession(); say('Your account and all its data were deleted') }
    catch (e) { say(e.message, true); setBusy(false) }
  }

  return (
    <div className="wrap page" style={{ maxWidth: 760 }}>
      <div className="page-head"><div><h1>Profile and settings</h1><p>Signed in as <b>{user.username}</b>.</p></div></div>

      <form className="panel" onSubmit={save} style={{ display: 'grid', gap: 18 }}>
        <h2>Viewer</h2>
        <div className="field" style={{ maxWidth: 220 }}>
          <label htmlFor="age">Age</label>
          <input id="age" type="number" min="3" max="99" inputMode="numeric" value={age} onChange={e => setAge(e.target.value)} />
          <span className="hint">Now: {user.tier_text}</span>
        </div>
        {Number(age) < 18 && (
          <div className="field">
            <span style={{ fontWeight: 600, fontSize: '.92rem' }}>Girl or boy? (optional)</span>
            <div className="seg" role="radiogroup" style={{ justifySelf: 'start' }}>
              {[[null, 'Prefer not to say'], ['F', 'Girl'], ['M', 'Boy']].map(([v, l]) => (
                <button type="button" key={l} role="radio" aria-checked={gender === v} className={gender === v ? 'on' : ''} onClick={() => setGender(v)}>{l}</button>
              ))}
            </div>
            <span className="hint">Only used for the very first suggestions, before anything is rated.</span>
          </div>
        )}
        <button className="btn primary" disabled={busy} style={{ justifySelf: 'start' }}>Save settings</button>
      </form>

      <section className="panel" style={{ marginTop: 24, display: 'grid', gap: 14 }}>
        <h2>Delete account</h2>
        <p className="muted">This deletes the account, every rating and every poster record for good. It cannot be undone.</p>
        <div className="field" style={{ maxWidth: 320 }}>
          <label htmlFor="confirm">Type your name to confirm</label>
          <input id="confirm" value={confirm} onChange={e => setConfirm(e.target.value)} autoComplete="off" />
        </div>
        <button className="btn danger" style={{ justifySelf: 'start' }} disabled={busy || confirm.trim().toLowerCase() !== user.username.toLowerCase()}
                onClick={remove}>Delete my account</button>
      </section>

      <button className="btn ghost" style={{ marginTop: 24 }} onClick={() => logout()}>Log out</button>
    </div>
  )
}
