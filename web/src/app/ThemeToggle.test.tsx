import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { startThemeSync, THEME_KEY } from './theme'
import { ThemeToggle } from './ThemeToggle'

type Listener = () => void

function stubMatchMedia(initiallyDark: boolean) {
  let matches = initiallyDark
  const listeners = new Set<Listener>()
  vi.stubGlobal(
    'matchMedia',
    vi.fn(() => ({
      get matches() {
        return matches
      },
      addEventListener: (_: string, listener: Listener) => listeners.add(listener),
      removeEventListener: (_: string, listener: Listener) => listeners.delete(listener),
    })),
  )
  return {
    set(dark: boolean) {
      matches = dark
      listeners.forEach((listener) => listener())
    },
  }
}

afterEach(() => {
  vi.unstubAllGlobals()
  window.localStorage.clear()
  delete document.documentElement.dataset.theme
})

describe('ThemeToggle', () => {
  it('is a switch named Dark theme, unchecked and offering the dark theme by default', () => {
    render(<ThemeToggle />)
    const toggle = screen.getByRole('switch', { name: 'Dark theme' })
    expect(toggle).not.toBeChecked()
    expect(toggle).toHaveAttribute('title', 'Switch to the dark theme')
  })

  it('pins dark on the first click and light on the second', async () => {
    const user = userEvent.setup()
    render(<ThemeToggle />)
    const toggle = screen.getByRole('switch', { name: 'Dark theme' })
    await user.click(toggle)
    expect(toggle).toBeChecked()
    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(window.localStorage.getItem(THEME_KEY)).toBe('dark')
    expect(toggle).toHaveAttribute('title', 'Switch to the light theme')
    await user.click(toggle)
    expect(toggle).not.toBeChecked()
    expect(window.localStorage.getItem(THEME_KEY)).toBe('light')
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('renders checked when dark is already stored', () => {
    window.localStorage.setItem(THEME_KEY, 'dark')
    render(<ThemeToggle />)
    expect(screen.getByRole('switch', { name: 'Dark theme' })).toBeChecked()
  })

  it('renders checked when the system scheme is dark and nothing is stored', () => {
    stubMatchMedia(true)
    render(<ThemeToggle />)
    expect(screen.getByRole('switch', { name: 'Dark theme' })).toBeChecked()
  })

  it('pins light on the first click when the system scheme is dark', async () => {
    stubMatchMedia(true)
    const user = userEvent.setup()
    render(<ThemeToggle />)
    const toggle = screen.getByRole('switch', { name: 'Dark theme' })
    await user.click(toggle)
    expect(toggle).not.toBeChecked()
    expect(window.localStorage.getItem(THEME_KEY)).toBe('light')
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('re-renders when the system scheme changes while nothing is pinned', () => {
    const media = stubMatchMedia(false)
    const stop = startThemeSync()
    try {
      render(<ThemeToggle />)
      const toggle = screen.getByRole('switch', { name: 'Dark theme' })
      expect(toggle).not.toBeChecked()
      act(() => media.set(true))
      expect(toggle).toBeChecked()
    } finally {
      stop()
    }
  })
})
