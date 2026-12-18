import { describe, expect, it } from 'vitest'
import {
  addDays,
  assessNeedBy,
  daysBetween,
  isIsoDate,
  leadTimeLabel,
  needByMessage,
  orderLeadTime,
  todayIso,
} from './needBy'

describe('calendar dates', () => {
  it('adds days across a month end, a year end and a leap day', () => {
    expect(addDays('2026-12-18', 10)).toBe('2026-12-28')
    expect(addDays('2026-12-28', 10)).toBe('2027-01-07')
    expect(addDays('2028-02-28', 1)).toBe('2028-02-29')
    expect(addDays('2027-02-28', 1)).toBe('2027-03-01')
    expect(addDays('2026-12-18', 0)).toBe('2026-12-18')
    expect(addDays('2026-12-18', -18)).toBe('2026-11-30')
  })

  it('counts whole days in either direction', () => {
    expect(daysBetween('2026-12-18', '2026-12-28')).toBe(10)
    expect(daysBetween('2026-12-28', '2026-12-18')).toBe(-10)
    expect(daysBetween('2026-12-18', '2026-12-18')).toBe(0)
    expect(daysBetween('2026-03-01', '2026-04-01')).toBe(31)
  })

  it('accepts only real dates written YYYY-MM-DD', () => {
    expect(isIsoDate('2026-12-18')).toBe(true)
    expect(isIsoDate('2026-02-30')).toBe(false)
    expect(isIsoDate('2026-13-01')).toBe(false)
    expect(isIsoDate('12/18/2026')).toBe(false)
    expect(isIsoDate('')).toBe(false)
    expect(() => addDays('nope', 1)).toThrow(RangeError)
  })

  it('reads today from the local clock', () => {
    expect(todayIso(new Date(2026, 11, 18, 23, 59))).toBe('2026-12-18')
    expect(todayIso(new Date(2026, 0, 5, 0, 1))).toBe('2026-01-05')
  })
})

describe('assessNeedBy', () => {
  it('is met with days to spare, met on the day, or missed by the shortfall', () => {
    expect(assessNeedBy('2026-12-18', 10, '2027-01-05')).toEqual({
      readyOn: '2026-12-28',
      slackDays: 8,
      met: true,
    })
    expect(assessNeedBy('2026-12-18', 10, '2026-12-28')).toEqual({
      readyOn: '2026-12-28',
      slackDays: 0,
      met: true,
    })
    expect(assessNeedBy('2026-12-18', 17, '2026-12-28')).toEqual({
      readyOn: '2027-01-04',
      slackDays: -7,
      met: false,
    })
  })

  it('says it in one sentence, naming the lead time', () => {
    expect(needByMessage(assessNeedBy('2026-12-18', 10, '2027-01-05'), 10)).toBe(
      'Ready to ship Dec 28, 2026 (10-day lead time), 8 days to spare.',
    )
    expect(needByMessage(assessNeedBy('2026-12-18', 10, '2026-12-29'), 10)).toBe(
      'Ready to ship Dec 28, 2026 (10-day lead time), 1 day to spare.',
    )
    expect(needByMessage(assessNeedBy('2026-12-18', 10, '2026-12-28'), 10)).toBe(
      'Ready to ship Dec 28, 2026 (10-day lead time), on your need-by date.',
    )
    expect(needByMessage(assessNeedBy('2026-12-18', 17, '2026-12-28'), 17)).toBe(
      'Ready to ship Jan 4, 2027 (17-day lead time), 7 days after your need-by date.',
    )
    expect(needByMessage(assessNeedBy('2026-12-18', 0, '2026-12-19'), 0)).toBe(
      'Ready to ship Dec 18, 2026 (ships from stock), 1 day to spare.',
    )
    expect(leadTimeLabel(0)).toBe('ships from stock')
  })
})

describe('orderLeadTime', () => {
  it('is set by the slowest configured line and names it', () => {
    expect(
      orderLeadTime([
        { productName: 'Pine trim 1x4' },
        { productName: 'Entry Door System', configuration: { leadTimeDays: 10 } },
        { productName: 'Fire door', configuration: { leadTimeDays: 17 } },
      ]),
    ).toEqual({ leadTimeDays: 17, setBy: 'Fire door' })
  })

  it('ships from stock when no line is configured', () => {
    expect(orderLeadTime([{ productName: 'Pine trim 1x4' }])).toEqual({ leadTimeDays: 0 })
    expect(orderLeadTime([])).toEqual({ leadTimeDays: 0 })
  })
})
