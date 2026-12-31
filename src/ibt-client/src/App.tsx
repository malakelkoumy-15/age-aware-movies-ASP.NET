import { BrowserRouter, Route, Routes } from 'react-router-dom'
import Site from './Site'
import VerifyPage from './pages/VerifyPage'

export default function App() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/auth/verify" element={<VerifyPage />} />
        <Route path="*" element={<Site />} />
      </Routes>
    </BrowserRouter>
  )
}
