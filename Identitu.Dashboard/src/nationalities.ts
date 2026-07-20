// ISO 3166-1 alpha-2 → Spanish country name.
//
// Only the codes that plausibly turn up in this data are listed. The dropdown is
// built from the codes the API reports as actually in use, so an unlisted code
// still shows up — as its raw two-letter code, via nationalityName below.
const NAMES: Record<string, string> = {
  AR: 'Argentina',
  BG: 'Bulgaria',
  BO: 'Bolivia',
  BR: 'Brasil',
  CL: 'Chile',
  CN: 'China',
  CO: 'Colombia',
  CU: 'Cuba',
  DE: 'Alemania',
  DO: 'República Dominicana',
  DZ: 'Argelia',
  EC: 'Ecuador',
  ES: 'España',
  FR: 'Francia',
  GB: 'Reino Unido',
  HN: 'Honduras',
  IT: 'Italia',
  MA: 'Marruecos',
  MX: 'México',
  NL: 'Países Bajos',
  PE: 'Perú',
  PK: 'Pakistán',
  PL: 'Polonia',
  PT: 'Portugal',
  PY: 'Paraguay',
  RO: 'Rumanía',
  RU: 'Rusia',
  SN: 'Senegal',
  UA: 'Ucrania',
  US: 'Estados Unidos',
  UY: 'Uruguay',
  VE: 'Venezuela',
}

export const nationalityName = (code: string) => NAMES[code] ?? code

// M/F/X matches what the API stores and validates (the ICAO MRZ convention).
export const SEX_OPTIONS = [
  { value: 'M', label: 'Hombre' },
  { value: 'F', label: 'Mujer' },
  { value: 'X', label: 'Otro' },
]
