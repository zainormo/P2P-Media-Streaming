import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import AnimatedContent from '../../shared/components/AnimatedContent'
import Navbar from '../../shared/components/Navbar'
import Footer from '../../shared/components/Footer'

export default function Landing() {
  const [email, setEmail] = useState('')
  const nav = useNavigate()

  const submit = (e) => {
    e.preventDefault()
    nav('/signup', { state: { email } })
  }

  return (
    <main className="page hero">
      <Navbar>
        <Link to="/login" className="btn btn-sm">Sign In</Link>
      </Navbar>
      <AnimatedContent
        trigger="mount"
        distance={100}
        direction="vertical"
        duration={0.8}
        ease="power3.out"
        blur={0}
        stagger={0.08}
        threshold={0.1}
        className="hero-content"
      >
        <p className="eyebrow">A DIFFERENT WAY TO DISCOVER FILM</p>
        <h1>Great stories travel together.</h1>
        <h3>Discover a film. Find your people. Stream peer to peer.</h3>
        <p>Personalized picks powered by your ratings, with independent demo films streamed from the Stremix peer network.</p>
        <form className="cta" onSubmit={submit}>
          <input aria-label="Email address" type="email" placeholder="Email address" value={email} onChange={(e) => setEmail(e.target.value)} required />
          <button className="btn btn-lg" type="submit">Create your account <span aria-hidden="true">›</span></button>
        </form>
      </AnimatedContent>
      <div className="landing-proof"><span>YOUR TASTE, LEARNED</span><span>PEER-POWERED PLAYBACK</span><span>OPEN MOVIE DEMOS</span></div>
      <Footer />
    </main>
  )
}
