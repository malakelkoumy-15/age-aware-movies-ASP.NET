import { useEffect, useRef, useState } from 'react'
import { Link, NavLink, Outlet } from 'react-router-dom'
import { useApp } from '../store'
import FilmDialog from './FilmDialog'

// Colour of the ticket = the highest age rating this account may see.
const TICKET = {
  'under 7': { c: 'var(--g)', top: 'G films', sub: 'for age 3–6' },
  '7-12': { c: 'var(--pg)', top: 'G and PG', sub: 'for age 7–12' },
  '13-17': { c: 'var(--pg13)', top: 'Up to PG-13', sub: 'for age 13–17' },
  '18+': { c: 'var(--r)', top: 'All films', sub: 'no age filter' },
}

export function Logo() {
  return (
    <svg viewBox="0 0 64 64" aria-hidden="true">
      <path d="M8 20a7 7 0 0 0 0 14v10h48V34a7 7 0 0 0 0-14V10H8z" fill="#FFC94A" />
      <circle cx="32" cy="27" r="7" fill="#17132E" />
    </svg>
  )
}

export function AgeTicket({ user }) {
  const t = TICKET[user.tier]
  return (
    <Link to="/settings" className="ticket" style={{ '--c': t.c }} title={user.tier_text}>
      <span className="age">{user.age}</span>
      <span className="rule"><b>{t.top}</b>{t.sub}</span>
    </Link>
  )
}

function AccountMenu() {
  const { user, logout } = useApp()
  const [open, setOpen] = useState(false)
  const ref = useRef()
  useEffect(() => {
    const close = e => !ref.current?.contains(e.target) && setOpen(false)
    document.addEventListener('click', close)
    return () => document.removeEventListener('click', close)
  }, [])
  return (
    <div className="menu" ref={ref}>
      <button onClick={() => setOpen(o => !o)} aria-expanded={open} aria-label="Account menu">
        {user.username[0].toUpperCase()}
      </button>
      {open && (
        <div className="menu-list" onClick={() => setOpen(false)}>
          <div className="who"><b>{user.username}</b><div className="muted small">{user.tier_text}</div></div>
          <Link to="/settings">Profile and settings</Link>
          <button onClick={() => logout()}>Log out</button>
        </div>
      )}
    </div>
  )
}

const LINKS = [
  ['/', 'For you', '🍿'],
  ['/discover', 'Discover', '⭐'],
  ['/ratings', 'My ratings', '🗂️'],
  ['/how', 'How it works', '⚙️'],
]

export default function Layout() {
  const { user } = useApp()
  return (
    <>
      <header className="topbar">
        <div className="wrap">
          <Link to="/" className="brand"><Logo /> Age-Aware Movies</Link>
          <nav className="nav" aria-label="Main">
            {LINKS.map(([to, label]) => <NavLink key={to} to={to} end={to === '/'}>{label}</NavLink>)}
          </nav>
          <div className="account" style={{ marginLeft: 'auto' }}>
            <AgeTicket user={user} />
            <AccountMenu />
          </div>
        </div>
      </header>
      <main><Outlet /></main>
      <footer className="footer">
        <div className="wrap">
          Ratings data: MovieLens-1M (F. M. Harper and J. A. Konstan, ACM TiiS 2015). Age labels: Wikidata (CC0) and TMDb.
          This product uses the TMDB API but is not endorsed or certified by TMDB. Built for the bachelor thesis
          “Recommendation Engines for Age-Appropriate Content Curation”.
        </div>
      </footer>
      <nav className="mobile-nav" aria-label="Main (mobile)">
        {LINKS.map(([to, label, icon]) => <NavLink key={to} to={to} end={to === '/'}><span>{icon}</span>{label}</NavLink>)}
      </nav>
      <FilmDialog />
    </>
  )
}
