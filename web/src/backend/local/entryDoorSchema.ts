import type { ConfiguratorSchema } from '../../api/storefrontApi'

/**
 * The entry-door configurator schema, as the Api publishes it at
 * `GET /api/v1/configurator/entry-door/schema`.
 *
 * The WebAssembly runtime exports only validation and pricing, so the preview serves the schema
 * from this copy. `entryDoorSchema.test.ts` compares it with the C# sources so the two cannot
 * drift apart unnoticed.
 */
export const entryDoorSchema: ConfiguratorSchema = {
  model: 'entry-door',
  name: 'Entry Door System',
  baseProductId: 'ENTRY-DOOR-SYS',
  options: [
    {
      id: 'material',
      label: 'Material',
      defaultValue: 'steel',
      values: [
        { value: 'steel', label: 'Steel' },
        { value: 'fiberglass', label: 'Fiberglass' },
      ],
    },
    {
      id: 'slabWidth',
      label: 'Slab width',
      defaultValue: '36',
      values: [
        { value: '36', label: '36 in' },
        { value: '30', label: '30 in' },
        { value: '32', label: '32 in' },
        { value: '34', label: '34 in' },
      ],
    },
    {
      id: 'height',
      label: 'Height',
      defaultValue: '80',
      values: [
        { value: '80', label: '80 in' },
        { value: '96', label: '96 in' },
      ],
    },
    {
      id: 'handing',
      label: 'Handing',
      defaultValue: 'right',
      values: [
        { value: 'right', label: 'Right-hand' },
        { value: 'left', label: 'Left-hand' },
      ],
    },
    {
      id: 'swing',
      label: 'Swing',
      defaultValue: 'inswing',
      values: [
        { value: 'inswing', label: 'Inswing' },
        { value: 'outswing', label: 'Outswing' },
      ],
    },
    {
      id: 'glass',
      label: 'Glass',
      defaultValue: 'none',
      values: [
        { value: 'none', label: 'None' },
        { value: 'halfLite', label: 'Half-lite' },
        { value: 'fullLite', label: 'Full-lite' },
        { value: 'decorative', label: 'Decorative' },
      ],
    },
    {
      id: 'sidelites',
      label: 'Sidelites',
      defaultValue: 'none',
      values: [
        { value: 'none', label: 'None' },
        { value: 'left', label: 'Left' },
        { value: 'right', label: 'Right' },
        { value: 'both', label: 'Both' },
      ],
    },
    {
      id: 'sideliteWidth',
      label: 'Sidelite width',
      defaultValue: 'none',
      values: [
        { value: 'none', label: 'None' },
        { value: '12', label: '12 in' },
        { value: '14', label: '14 in' },
      ],
    },
    {
      id: 'transom',
      label: 'Transom',
      defaultValue: 'no',
      values: [
        { value: 'no', label: 'No' },
        { value: 'yes', label: 'Yes' },
      ],
    },
    {
      id: 'jambDepth',
      label: 'Jamb depth',
      defaultValue: '4.5625',
      values: [
        { value: '4.5625', label: '4-9/16"' },
        { value: '6.5625', label: '6-9/16"' },
      ],
    },
    {
      id: 'bore',
      label: 'Bore',
      defaultValue: 'single',
      values: [
        { value: 'single', label: 'Single' },
        { value: 'double', label: 'Double' },
      ],
    },
    {
      id: 'hingeType',
      label: 'Hinges',
      defaultValue: 'standard',
      values: [
        { value: 'standard', label: 'Standard' },
        { value: 'spring', label: 'Spring' },
      ],
    },
    {
      id: 'finish',
      label: 'Finish',
      defaultValue: 'primed',
      values: [
        { value: 'primed', label: 'Primed' },
        { value: 'painted', label: 'Painted' },
        { value: 'stained', label: 'Stained' },
      ],
    },
    {
      id: 'brickMold',
      label: 'Brick mold',
      defaultValue: 'yes',
      values: [
        { value: 'yes', label: 'Yes' },
        { value: 'no', label: 'No' },
      ],
    },
    {
      id: 'fireRating',
      label: 'Fire rating',
      defaultValue: 'none',
      values: [
        { value: 'none', label: 'None' },
        { value: '20min', label: '20 minute' },
      ],
    },
  ],
  rules: [
    {
      id: 'EX-FIRE-GLASS',
      kind: 'excludes',
      description: 'A 20-minute fire rating excludes full-lite and decorative glass.',
    },
    {
      id: 'EX-STAIN-STEEL',
      kind: 'excludes',
      description: 'A stained finish excludes a steel slab.',
    },
    {
      id: 'EX-FIRE-SIDELITES',
      kind: 'excludes',
      description: 'A 20-minute fire rating excludes sidelites.',
    },
    {
      id: 'EX-FIRE-TRANSOM',
      kind: 'excludes',
      description: 'A 20-minute fire rating excludes a transom.',
    },
    {
      id: 'EX-DECOR-30',
      kind: 'excludes',
      description: 'Decorative glass excludes a 30-inch slab.',
    },
    {
      id: 'RQ-FIRE-STEEL',
      kind: 'requires',
      description: 'A 20-minute fire rating requires a steel slab.',
    },
    {
      id: 'RQ-FIRE-SPRING',
      kind: 'requires',
      description: 'A 20-minute fire rating requires spring hinges.',
    },
    {
      id: 'RQ-TRANSOM-80',
      kind: 'requires',
      description: 'A transom requires the 80-inch height.',
    },
    {
      id: 'RQ-SIDELITE-WIDTH',
      kind: 'requires',
      description: 'Sidelites require a sidelite width, and a sidelite width requires sidelites.',
    },
    { id: 'RQ-SPRING-STEEL', kind: 'requires', description: 'Spring hinges require a steel slab.' },
    {
      id: 'DV-UNIT-WIDTH',
      kind: 'derived',
      description: 'Unit width: slab plus sidelites and mullions plus the jamb allowance.',
    },
    {
      id: 'DV-UNIT-HEIGHT',
      kind: 'derived',
      description: 'Unit height: slab height plus threshold, head jamb and any transom.',
    },
    {
      id: 'DV-ROUGH-OPENING',
      kind: 'derived',
      description: 'Rough opening: unit size plus the margin.',
    },
    { id: 'AD-MATERIAL', kind: 'adder', description: 'Fiberglass slab adder.' },
    {
      id: 'AD-WIDTH',
      kind: 'adder',
      description: '34-inch slab adder; the 30, 32 and default 36-inch slabs are included.',
    },
    { id: 'AD-HEIGHT', kind: 'adder', description: '96-inch height adder with two extra days.' },
    {
      id: 'AD-GLASS',
      kind: 'adder',
      description: 'Glass adder by style; decorative adds three days.',
    },
    {
      id: 'AD-SIDELITES',
      kind: 'adder',
      description: 'Sidelite adder per panel, plus more for the 14-inch panel.',
    },
    { id: 'AD-TRANSOM', kind: 'adder', description: 'Transom adder with two extra days.' },
    { id: 'AD-JAMB', kind: 'adder', description: '6-9/16 inch jamb adder.' },
    { id: 'AD-BORE', kind: 'adder', description: 'Double bore adder.' },
    { id: 'AD-HINGE', kind: 'adder', description: 'Spring hinge adder.' },
    { id: 'AD-FINISH', kind: 'adder', description: 'Painted adds three days; stained adds five.' },
    {
      id: 'AD-BRICKMOLD',
      kind: 'adder',
      description: 'Brick mold is included; selecting none removes nothing and adds nothing.',
    },
    {
      id: 'AD-FIRE',
      kind: 'adder',
      description: '20-minute fire rating adder with seven extra days.',
    },
  ],
  constants: {
    jambAllowanceIn: 2,
    mullionIn: 1.25,
    thresholdIn: 1.5,
    headJambIn: 0.75,
    transomHeightIn: 14,
    roughOpeningMarginIn: 0.5,
  },
}
