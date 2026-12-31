import { Navigate, Route, Routes } from 'react-router-dom'
import { AppProvider, useApp } from './store'
import Layout from './components/Layout'
import Auth from './pages/Auth'
import Discover from './pages/Discover'
import Home from './pages/Home'
import HowItWorks from './pages/HowItWorks'
import MyRatings from './pages/MyRatings'
import Settings from './pages/Settings'

function Pages() {
  const { user, ready } = useApp()
  if (!ready) return <div className="empty" style={{ minHeight: '100vh', alignContent: 'center' }}><p>Loading Age-Aware Movies…</p></div>
  if (!user) return <Auth />
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<Home />} />
        <Route path="discover" element={<Discover />} />
        <Route path="ratings" element={<MyRatings />} />
        <Route path="how" element={<HowItWorks />} />
        <Route path="settings" element={<Settings />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  )
}

export default function Site() {
  return <AppProvider><Pages /></AppProvider>
}
