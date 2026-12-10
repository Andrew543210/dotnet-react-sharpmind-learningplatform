const pluralRules = new Intl.PluralRules('uk-UA')
// Ukrainian needs three noun forms: 1 модуль, 2 модулі, 5 модулів.
export const noun = (count: number, one: string, few: string, many: string) => {
  const forms: Partial<Record<Intl.LDMLPluralRule, string>> = { one, few }
  return forms[pluralRules.select(count)] ?? many
}
export const plural = (count: number, one: string, few: string, many: string) =>
  `${count} ${noun(count, one, few, many)}`
