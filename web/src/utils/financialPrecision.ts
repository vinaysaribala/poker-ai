export type ValidationResult =
  | { valid: true; message: string }
  | { valid: false; message: string }

type ExactDecimal = { numerator: bigint; denominator: bigint }

const MAX_BUY_IN_UNITS = 1000n
const MAX_POINTS_PER_BUY_IN = 1_000_000n
const MAX_RETURNED_POINTS = 100_000_000_000n
const MAX_EXPENSE_CENTS = 100_000_000n

function parseDecimal(value: string): ExactDecimal | null {
  const text = value.trim()
  if (text.length > 64) return null
  if (!/^(?:0|[1-9]\d*)(?:\.\d+)?$/.test(text)) return null

  const [whole, fraction = ''] = text.split('.')
  const digits = `${whole}${fraction}`
  const denominator = 10n ** BigInt(fraction.length)
  return { numerator: BigInt(digits), denominator }
}

// Only convert to a JS number after establishing a small, exact integer.
export function buyInHalves(text: string, maxHalves: number): number | null {
  const value = parseDecimal(text)
  if (!value || value.numerator === 0n) return null
  const doubled = value.numerator * 2n
  if (doubled % value.denominator !== 0n) return null
  const halves = doubled / value.denominator
  return halves <= BigInt(maxHalves) ? Number(halves) : null
}

function validRatio(pointsPerBuyIn: number): boolean {
  return (
    Number.isSafeInteger(pointsPerBuyIn) &&
    pointsPerBuyIn > 0 &&
    pointsPerBuyIn % 2 === 0 &&
    BigInt(pointsPerBuyIn) <= MAX_POINTS_PER_BUY_IN
  )
}

function exactPoints(value: string, pointsPerBuyIn: number): bigint | null {
  const decimal = parseDecimal(value)
  if (!decimal || !validRatio(pointsPerBuyIn)) return null

  const pointsNumerator = decimal.numerator * BigInt(pointsPerBuyIn)
  if (pointsNumerator % decimal.denominator !== 0n) return null
  return pointsNumerator / decimal.denominator
}

export function validateBuyInUnits(value: string, pointsPerBuyIn: number): ValidationResult {
  if (!validRatio(pointsPerBuyIn)) {
    return { valid: false, message: 'Configure a positive, even whole points-per-buy-in value no greater than 1,000,000.' }
  }

  const decimal = parseDecimal(value)
  if (!decimal) return { valid: false, message: 'Enter a positive decimal buy-in amount.' }

  if (decimal.numerator === 0n) {
    return { valid: false, message: 'Buy-in quantity must be greater than zero.' }
  }

  if (decimal.numerator > MAX_BUY_IN_UNITS * decimal.denominator) {
    return { valid: false, message: 'A single purchase cannot exceed 1,000 buy-in units.' }
  }

  if ((decimal.numerator * 2n) % decimal.denominator !== 0n) {
    return { valid: false, message: 'Purchases must use whole or half buy-in increments.' }
  }

  const points = exactPoints(value, pointsPerBuyIn)
  if (points === null) {
    return {
      valid: false,
      message: 'This amount produces fractional points. Enter a value that converts exactly to whole points.',
    }
  }

  return { valid: true, message: `Accepted: ${points.toString()} whole points.` }
}

export function validateWholePoints(value: string): ValidationResult {
  const text = value.trim()
  if (!/^(0|[1-9]\d*)$/.test(text)) {
    return { valid: false, message: 'Return points must be a nonnegative whole number.' }
  }
  if (text.length > 12 || BigInt(text) > MAX_RETURNED_POINTS) {
    return { valid: false, message: 'Returned points cannot exceed 100,000,000,000.' }
  }
  return { valid: true, message: 'Accepted: whole points are preserved exactly.' }
}

export function validateReturnUnits(value: string, pointsPerBuyIn: number): ValidationResult {
  if (!validRatio(pointsPerBuyIn)) {
    return { valid: false, message: 'Configure a positive, even whole points-per-buy-in value no greater than 1,000,000.' }
  }
  const points = exactPoints(value, pointsPerBuyIn)
  if (points === null) {
    return { valid: false, message: 'Enter buy-in units that convert exactly to whole points.' }
  }
  if (points > MAX_RETURNED_POINTS) {
    return { valid: false, message: 'Returned points cannot exceed 100,000,000,000.' }
  }
  return { valid: true, message: `Accepted: ${points.toString()} whole points.` }
}

export function validateExpenseCents(value: string): ValidationResult {
  const decimal = parseDecimal(value)
  if (!decimal) return { valid: false, message: 'Enter a valid expense amount.' }

  const fractionLength = value.trim().split('.')[1]?.length ?? 0
  if (fractionLength > 2) {
    return { valid: false, message: 'Expense amounts support at most two decimal places.' }
  }

  const centsNumerator = decimal.numerator * 100n
  if (centsNumerator % decimal.denominator !== 0n) {
    return { valid: false, message: 'Expense amount cannot be represented exactly in cents.' }
  }

  const cents = centsNumerator / decimal.denominator
  if (cents <= 0n) return { valid: false, message: 'Expense amount must be greater than zero.' }
  if (cents > MAX_EXPENSE_CENTS) {
    return { valid: false, message: 'An individual expense cannot exceed 1,000,000 currency units.' }
  }
  return { valid: true, message: `Accepted: ${cents.toString()} cents.` }
}

export function validateSignedPoints(value: string): ValidationResult {
  const text = value.trim()
  if (text.length > 64 || !/^[+-]?(0|[1-9]\d*)$/.test(text)) {
    return { valid: false, message: 'Adjustment must be a whole-point integer, with an optional sign.' }
  }
  return { valid: true, message: 'Accepted: whole-point adjustment.' }
}

export function formatPointEquivalent(pointsValue: string, pointsPerBuyIn: number): string {
  const text = pointsValue.trim()
  if (
    !/^(0|[1-9]\d*)$/.test(text) ||
    text.length > 12 ||
    !validRatio(pointsPerBuyIn)
  ) return ''
  const points = BigInt(text)
  if (points > MAX_RETURNED_POINTS) return ''

  const denominator = BigInt(pointsPerBuyIn)
  const scaled = (points * 10_000n) / denominator
  const whole = scaled / 10_000n
  const fraction = (scaled % 10_000n).toString().padStart(4, '0')
  const exact = (points * 10_000n) % denominator === 0n
  const formatted = fraction === '0000' ? whole.toString() : `${whole}.${fraction.replace(/0+$/, '')}`
  return exact ? formatted : `≈${formatted}`
}

export function convertExactUnitsToPoints(value: string, pointsPerBuyIn: number): string | null {
  const points = exactPoints(value, pointsPerBuyIn)
  if (points === null || points > MAX_RETURNED_POINTS) return null
  return points.toString()
}
