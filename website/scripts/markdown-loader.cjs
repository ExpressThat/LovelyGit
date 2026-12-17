// Import the guides as text so the Worker never needs a local filesystem.
module.exports = function markdown(source) {
  return "export default " + JSON.stringify(source) + ";";
};
