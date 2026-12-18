import { describe, expect, it } from 'vitest'
import {
  validateBuyInUnits,
  convertExactUnitsToPoints,
  validateExpenseCents,
  formatPointEquivalent,
  validateReturnUnits,
  validateSignedPoints,
  validateWholePoints,
} from './financialPrecision'

describe('synthetic financial precision', () => {
  it('requires whole or half-unit purchases that convert to whole points', () => {
    expect(validateBuyInUnits('1.0', 200)).toMatchObject({ valid: true })
    expect(validateBuyInUnits('1.5', 200)).toMatchObject({ valid: true })
    expect(validateBuyInUnits('1.25', 200)).toMatchObject({ valid: false })
    expect(validateBuyInUnits('1.185', 200)).toMatchObject({ valid: false })
    expect(validateBuyInUnits('1.002', 200)).toMatchObject({ valid: false })
  })

  it('enforces inclusive single-purchase and ratio limits', () => {
    expect(validateBuyInUnits('9.5', 200)).toMatchObject({ valid: true })
    expect(validateBuyInUnits('1000', 200)).toMatchObject({ valid: true })
    expect(validateBuyInUnits('1000.5', 200)).toMatchObject({ valid: false })
    expect(validateBuyInUnits('1000', 1_000_002)).toMatchObject({ valid: false })
  })

  it('accepts zero and enforces point and converted-return limits', () => {
    expect(validateWholePoints('0')).toMatchObject({ valid: true })
    expect(validateWholePoints('100')).toMatchObject({ valid: true })
    expect(validateWholePoints('-1')).toMatchObject({ valid: false })
    expect(validateWholePoints('100000000000')).toMatchObject({ valid: true })
    expect(validateWholePoints('100000000001')).toMatchObject({ valid: false })
    expect(validateReturnUnits('0', 300)).toMatchObject({ valid: true })
    expect(validateReturnUnits('0.3333', 300)).toMatchObject({ valid: false })
    expect(validateReturnUnits('500000000', 200)).toMatchObject({ valid: true })
    expect(validateReturnUnits('500000000.005', 200)).toMatchObject({ valid: false })
  })

  it('retains whole points across exact and approximate buy-in displays', () => {
    expect(formatPointEquivalent('600', 300)).toBe('2')
    expect(formatPointEquivalent('100', 300)).toBe('≈0.3333')
    expect(convertExactUnitsToPoints('2', 300)).toBe('600')
    expect(convertExactUnitsToPoints('0.3333', 300)).toBeNull()
    expect(convertExactUnitsToPoints('0', 300)).toBe('0')
  })

  it('supports cent precision and enforces inclusive expense limits', () => {
    expect(validateExpenseCents('100.00')).toMatchObject({ valid: true })
    expect(validateExpenseCents('100.01')).toMatchObject({ valid: true })
    expect(validateExpenseCents('100.001')).toMatchObject({ valid: false })
    expect(validateExpenseCents('1000000.00')).toMatchObject({ valid: true })
    expect(validateExpenseCents('1000000.01')).toMatchObject({ valid: false })
  })

  it('rejects fractional adjustment points', () => {
    expect(validateSignedPoints('-5')).toMatchObject({ valid: true })
    expect(validateSignedPoints('+10')).toMatchObject({ valid: true })
    expect(validateSignedPoints('5.5')).toMatchObject({ valid: false })
  })
})
