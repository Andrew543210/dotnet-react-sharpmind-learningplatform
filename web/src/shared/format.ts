export const date = (value: string) =>
  new Intl.DateTimeFormat('uk-UA', { dateStyle: 'medium' }).format(new Date(value))
// Ukrainian writes a decimal comma: 1,5 год, 2,25 МіБ.
const decimal = (value: number, digits: number) =>
  new Intl.NumberFormat('uk-UA', { maximumFractionDigits: digits }).format(value)
export const duration = (minutes: number) => `${decimal(minutes / 60, 1)} год`
export const mebibytes = (bytes: number) => `${decimal(bytes / 1048576, 2)} МіБ`
const pluralRules = new Intl.PluralRules('uk-UA')
// Ukrainian needs three noun forms: 1 модуль, 2 модулі, 5 модулів.
export const noun = (count: number, one: string, few: string, many: string) => {
  const forms: Partial<Record<Intl.LDMLPluralRule, string>> = { one, few }
  return forms[pluralRules.select(count)] ?? many
}
export const plural = (count: number, one: string, few: string, many: string) =>
  `${count} ${noun(count, one, few, many)}`
