import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { THEME_KEY } from './theme'
import { ThemeToggle } from './ThemeToggle'

afterEach(() => {
  window.localStorage.clear()
  delete document.documentElement.dataset.theme
})

describe('ThemeToggle', () => {
  it('is a select named Theme with System, Light and Dark, defaulting to System', () => {
    render(<ThemeToggle />)
    const select = screen.getByRole('combobox', { name: 'Theme' })
    expect(select).toHaveValue('system')
    expect(screen.getAllByRole('option').map((option) => option.textContent)).toEqual([
      'System',
      'Light',
      'Dark',
    ])
  })

  it('sets the attribute and the stored key, and clears the key for System', async () => {
    const user = userEvent.setup()
    render(<ThemeToggle />)
    const select = screen.getByRole('combobox', { name: 'Theme' })
    await user.selectOptions(select, 'Dark')
    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(window.localStorage.getItem(THEME_KEY)).toBe('dark')
    expect(select).toHaveValue('dark')
    await user.selectOptions(select, 'System')
    expect(window.localStorage.getItem(THEME_KEY)).toBeNull()
    expect(document.documentElement.dataset.theme).toBe('light')
  })
})
