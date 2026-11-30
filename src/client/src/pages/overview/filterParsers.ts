import { createParser, parseAsArrayOf, parseAsInteger, parseAsIsoDate, SingleParser } from "nuqs";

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
