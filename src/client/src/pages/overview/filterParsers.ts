import { WorkflowStatus } from "@swissgeol/ui-core";
import {
  createParser,
  parseAsArrayOf,
  parseAsFloat,
  parseAsInteger,
  parseAsIsoDate,
  parseAsString,
  parseAsStringLiteral,
  SingleParser,
} from "nuqs";
import { parseAsPolygon } from "./polygonFilter.ts";
import { SessionKeys } from "./SessionKey.ts";

// The API reads IDs as signed 32-bit integers and rejects the whole request when one lies outside that range.
const apiIntegerLimit = 2 ** 31;

// The API rejects the whole request when a list filter holds more entries than this.
const maxApiListLength = 100;

/**
 * Parses a comma separated list the way `parseAsArrayOf` does, but drops a list the API would reject
 * and an empty one, which the filter drawer never produces.
 */
export const parseAsApiList = <Item>(itemParser: SingleParser<Item>) => {
  const listParser = parseAsArrayOf(itemParser);
  return createParser({
    parse: value => {
      const list = listParser.parse(value);
      return list !== null && list.length > 0 && list.length <= maxApiListLength ? list : null;
    },
    serialize: listParser.serialize,
    eq: listParser.eq,
  });
};

/** Parses an ID the way `parseAsInteger` does, but drops one the API would reject. */
export const parseAsApiInteger = createParser({
  parse: value => {
    const integer = parseAsInteger.parse(value);
    return integer !== null && integer >= -apiIntegerLimit && integer < apiIntegerLimit ? integer : null;
  },
  serialize: parseAsInteger.serialize,
  eq: parseAsInteger.eq,
});

// The filter drawer ignores earlier years, which a date picker produces while a year is typed digit by digit.
const lastIgnoredFilterYear = 1800;

const isFilterDate = (value: string) => {
  const date = parseAsIsoDate.parse(value);
  return date !== null && parseAsIsoDate.serialize(date) === value && date.getUTCFullYear() > lastIgnoredFilterYear;
};

/**
 * Parses a date bound as the `yyyy-MM-dd` string the date picker produces. Unlike `parseAsIsoDate`, the value
 * stays a string, so the session can store it as it is and read it back.
 */
export const parseAsFilterDate = createParser({
  parse: value => (isFilterDate(value) ? value : null),
  serialize: value => value,
});

// Filter fields
export const filterParsers = {
  originalName: parseAsString,
  projectName: parseAsString,
  name: parseAsString,
  statusId: parseAsApiList(parseAsApiInteger),
  typeId: parseAsApiList(parseAsApiInteger),
  purposeId: parseAsApiList(parseAsApiInteger),
  workgroupId: parseAsApiList(parseAsApiInteger),
  restrictionId: parseAsApiList(parseAsApiInteger),
  canton: parseAsApiList(parseAsString),
  municipality: parseAsApiList(parseAsString),
  logToolTypeId: parseAsApiList(parseAsApiInteger),
  sourceTypeId: parseAsApiList(parseAsApiInteger),
  identifierTypeId: parseAsApiList(parseAsApiInteger),
  identifierValue: parseAsString,
  restrictionUntilFrom: parseAsFilterDate,
  restrictionUntilTo: parseAsFilterDate,
  totalDepthMin: parseAsFloat,
  totalDepthMax: parseAsFloat,
  topBedrockFreshMdMin: parseAsFloat,
  topBedrockFreshMdMax: parseAsFloat,
  topBedrockWeatheredMdMin: parseAsFloat,
  topBedrockWeatheredMdMax: parseAsFloat,
  nationalInterest: parseAsStringLiteral(["true", "false", "null"] as const),
  coreRepositoryStored: parseAsStringLiteral(["true", "false", "null"] as const),
  topBedrockIntersected: parseAsStringLiteral(["true", "false", "null"] as const),
  hasGroundwater: parseAsStringLiteral(["true", "false", "null"] as const),
  hasGeometry: parseAsStringLiteral(["true", "false", "null"] as const),
  hasLogs: parseAsStringLiteral(["true", "false", "null"] as const),
  hasProfiles: parseAsStringLiteral(["true", "false", "null"] as const),
  hasPhotos: parseAsStringLiteral(["true", "false", "null"] as const),
  hasDocuments: parseAsStringLiteral(["true", "false", "null"] as const),
  workflowStatus: parseAsApiList(parseAsStringLiteral(Object.values(WorkflowStatus))),
  polygon: parseAsPolygon,
};

export type FilterKey = keyof typeof filterParsers;

/**
 * The overview filters saved in the session, each read like a filter link, so a value the filter panel
 * could not have produced is left out.
 */
export const readFilterValuesFromSession = () =>
  Object.fromEntries(
    (Object.keys(filterParsers) as FilterKey[]).flatMap(key => {
      const sessionValue = sessionStorage.getItem(SessionKeys[key]);
      const value = sessionValue === null ? null : filterParsers[key].parse(sessionValue);
      return value === null ? [] : [[key, value] as const];
    }),
  );
