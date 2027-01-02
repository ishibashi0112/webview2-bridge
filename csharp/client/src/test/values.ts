import * as fc from "fast-check";

/** bridge.generated.ts の contract の形 */
export interface Contract {
  readonly methods: Readonly<Record<string, string | null>>;
  readonly types: Readonly<Record<string, readonly string[] | Readonly<Record<string, string>>>>;
}

/** 業務のデータに出てきやすく、つまずきやすい文字。SQL や HTML の記号、全角の空白、改行、絵文字、はしご高など */
const characters = ["a", "B", "0", "-", "あ", "ア", "ｱ", "漢", " ", "　", "\n", "\t", "'", '"', "%", "_", "\\", "<", "&", ",", "é", "髙", "𠮷", "😀"];

const text = fc.oneof(
  { arbitrary: fc.string({ unit: fc.constantFrom(...characters), maxLength: 8 }), weight: 9 },
  { arbitrary: fc.constant("長い文".repeat(200)), weight: 1 },
);

const primitives: Record<string, fc.Arbitrary<unknown>> = {
  string: text,
  boolean: fc.boolean(),
  int: fc.oneof(fc.integer({ min: -10, max: 100 }), fc.integer({ min: -(2 ** 31), max: 2 ** 31 - 1 })),
  long: fc.oneof(fc.integer({ min: -10, max: 100 }), fc.maxSafeInteger()),
  number: fc.oneof(fc.integer({ min: -1000, max: 100_000 }).map((n) => n / 100), fc.integer({ min: -(10 ** 12), max: 10 ** 12 })),
  dateTime: fc.date({ min: new Date("1900-01-01T00:00:00Z"), max: new Date("2100-01-01T00:00:00Z"), noInvalidDate: true }).map((d) => d.toISOString().slice(0, 19)),
};

/** 契約の型の、でたらめな値。自分を子に持つ型で終わらなくならないよう、深い所では一覧を空にし、省略できる項目を省く */
export function valueOf(contract: Contract, type: string, values: Readonly<Record<string, readonly unknown[]>>, depth = 0): fc.Arbitrary<unknown> {
  const primitive = primitives[type];
  if (primitive) return primitive;
  const deep = depth > 3;
  if (type.endsWith("[]")) return deep ? fc.constant([]) : fc.array(valueOf(contract, type.slice(0, -2), values, depth + 1), { maxLength: 4 });
  if (type.endsWith("{}")) return deep ? fc.constant({}) : fc.dictionary(text, valueOf(contract, type.slice(0, -2), values, depth + 1), { maxKeys: 4, noNullPrototype: true });
  const shape = contract.types[type];
  if (!shape) throw new Error(`契約に ${type} がありません。pnpm gen で bridge.generated.ts を作り直してください`);
  if (isChoices(shape)) return fc.constantFrom(...shape);

  const properties: Record<string, fc.Arbitrary<unknown>> = {};
  const required: string[] = [];
  for (const [key, propertyType] of Object.entries(shape)) {
    const name = key.replace(/\?$/, "");
    if (name === key) required.push(name);
    else if (deep) continue;
    const any = valueOf(contract, propertyType, values, depth + 1);
    const known = values[name];
    properties[name] = known?.length ? fc.oneof({ arbitrary: fc.constantFrom(...known), weight: 3 }, { arbitrary: any, weight: 1 }) : any;
  }
  return fc.record(properties, { requiredKeys: required, noNullPrototype: true });
}

function isChoices(shape: readonly string[] | Readonly<Record<string, string>>): shape is readonly string[] {
  return Array.isArray(shape);
}
