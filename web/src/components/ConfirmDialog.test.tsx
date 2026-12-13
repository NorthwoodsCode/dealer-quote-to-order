import { fireEvent, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ConfirmDialog } from './ConfirmDialog'

function renderDialog(open: boolean, overrides: Partial<Parameters<typeof ConfirmDialog>[0]> = {}) {
  const onConfirm = vi.fn()
  const onCancel = vi.fn()
  render(
    <ConfirmDialog
      open={open}
      title="Reset the demo?"
      message="Orders, the cart, the logs and the chaos settings go."
      confirmLabel="Yes, reset"
      onConfirm={onConfirm}
      onCancel={onCancel}
      {...overrides}
    />,
  )
  return { onConfirm, onCancel }
}

describe('ConfirmDialog', () => {
  it('is a named dialog with the message and both actions when open', () => {
    renderDialog(true)
    const dialog = screen.getByRole('dialog', { name: 'Reset the demo?' })
    expect(dialog).toHaveAttribute('open')
    expect(dialog).toHaveTextContent('Orders, the cart, the logs and the chaos settings go.')
    expect(screen.getByRole('button', { name: 'Cancel' })).toHaveFocus()
    expect(screen.getByRole('button', { name: 'Yes, reset' })).toBeInTheDocument()
  })

  it('is closed when not open', () => {
    renderDialog(false)
    expect(screen.queryByRole('dialog')).toBeNull()
  })

  it('confirms and cancels through the buttons', async () => {
    const user = userEvent.setup()
    const { onConfirm, onCancel } = renderDialog(true)
    await user.click(screen.getByRole('button', { name: 'Yes, reset' }))
    expect(onConfirm).toHaveBeenCalledTimes(1)
    await user.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('treats Escape (the native cancel event) as cancel', () => {
    const { onCancel } = renderDialog(true)
    fireEvent(screen.getByRole('dialog'), new Event('cancel', { bubbles: false, cancelable: true }))
    expect(onCancel).toHaveBeenCalledTimes(1)
  })

  it('disables both buttons while busy', () => {
    renderDialog(true, { busy: true })
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Yes, reset' })).toBeDisabled()
  })
})
